using NetTopologySuite.Geometries;
using Patika.Application.Abstractions;
using Patika.Application.Common;
using Patika.Domain.Entities;

namespace Patika.Application.Photos;

/// <summary>Fotoğrafla birlikte gelen bilgiler (telefon fotoğrafın EXIF'inden okur). Hepsi isteğe bağlı.</summary>
public sealed record PhotoUploadInfo(double? Latitude, double? Longitude, DateTimeOffset? TakenAt);

public sealed record TrailPhotoResponse(
    Guid Id,
    Guid TrailId,
    double? Latitude, // konum bilinmiyorsa null: haritada gösterilmez, sadece galeride
    double? Longitude,
    DateTime? TakenAt,
    int Width,
    int Height,
    DateTime CreatedAt,
    string ImageUrl,
    string ThumbnailUrl,
    string UserName, // ekleyen
    bool CanDelete); // isteği gönderen ekleyen ya da rotanın sahibiyse

/// <summary>Yükleme sonucu: başarılıysa Photo dolu; rota bulunamadıysa TrailNotFound; değilse Errors.</summary>
public sealed record PhotoUploadResult(TrailPhotoResponse? Photo, bool TrailNotFound, Dictionary<string, string[]> Errors)
{
    public static PhotoUploadResult NotFound() => new(null, true, []);
    public static PhotoUploadResult Invalid(string field, string message) => new(null, false, new() { [field] = [message] });
}

/// <summary>Fotoğrafın JPEG baytları.</summary>
public sealed record PhotoImage(byte[] Bytes)
{
    public const string ContentType = "image/jpeg";
}

public interface ITrailPhotoService
{
    /// <summary>Görebildiği bir rotaya (herkese açık ya da kendi rotası) fotoğraf ekler.</summary>
    Task<PhotoUploadResult> UploadAsync(Guid trailId, Stream image, PhotoUploadInfo info, CancellationToken ct = default);

    /// <summary>Rotanın fotoğrafları. Rota yoksa ya da görme izni yoksa null.</summary>
    Task<IReadOnlyList<TrailPhotoResponse>?> ListAsync(Guid trailId, CancellationToken ct = default);

    /// <summary>Resmin kendisi. Fotoğraf yoksa ya da rotasını görme izni yoksa null.</summary>
    Task<PhotoImage?> GetImageAsync(Guid photoId, bool thumbnail, CancellationToken ct = default);

    /// <summary>Kendi eklediği ya da kendi rotasındaki fotoğrafı siler. Yoksa ya da yetkisi yoksa false.</summary>
    Task<bool> DeleteAsync(Guid photoId, CancellationToken ct = default);
}

public sealed class TrailPhotoService(
    ITrailPhotoRepository photos, IImageProcessor images, ICurrentUser currentUser, TimeProvider clock,
    Notifications.INotifier notifier) : ITrailPhotoService
{
    /// <summary>Veritabanı ücretsiz katmanda küçük (~0,5 GB): bir kişi bir rotayı galeriye çevirmesin.</summary>
    public const int MaxPhotosPerUserPerTrail = 30;

    /// <summary>Herkesin eklediği toplam: çok yürünen bir rotada bile kart hızlı açılsın.</summary>
    public const int MaxPhotosPerTrail = 100;

    /// <summary>
    /// Konumu rotadan bundan uzak olan fotoğraf yine eklenir ama haritada gösterilmez: büyük ihtimalle
    /// başka bir gün/yerde çekilmiş ya da GPS saçmalamış. Haritada rotanın yanında yanlış yerde durmasın.
    /// </summary>
    public const double MaxDistanceFromTrailMeters = 1000;

    public async Task<PhotoUploadResult> UploadAsync(Guid trailId, Stream image, PhotoUploadInfo info, CancellationToken ct = default)
    {
        if (info.Latitude.HasValue != info.Longitude.HasValue)
            return PhotoUploadResult.Invalid("location", Lang.Pick("Enlem ve boylam birlikte gönderilmeli.", "Latitude and longitude must be sent together."));
        if (info.Latitude is { } lat && (lat is < -90 or > 90 || info.Longitude is < -180 or > 180))
            return PhotoUploadResult.Invalid("location", Lang.Pick("Konum geçersiz.", "Invalid location."));

        var location = info.Latitude is { } la && info.Longitude is { } lo ? Geography.Point(la, lo) : null;
        var userId = currentUser.RequireUserId();

        // Önce ucuz kontroller (rotayı görebiliyor muyum, yer var mı), sonra pahalı resim işleme.
        var target = await photos.GetUploadTargetAsync(trailId, userId, location, MaxDistanceFromTrailMeters, ct);
        if (target is null) return PhotoUploadResult.NotFound();
        if (target.MyPhotoCount >= MaxPhotosPerUserPerTrail)
            return PhotoUploadResult.Invalid("photo", Lang.Pick(
                $"Bir rotaya en fazla {MaxPhotosPerUserPerTrail} fotoğraf ekleyebilirsin.",
                $"You can add at most {MaxPhotosPerUserPerTrail} photos to a trail."));
        if (target.TrailPhotoCount >= MaxPhotosPerTrail)
            return PhotoUploadResult.Invalid("photo", Lang.Pick(
                $"Bu rotanın fotoğraf sınırı ({MaxPhotosPerTrail}) doldu.",
                $"This trail already has the maximum of {MaxPhotosPerTrail} photos."));

        ProcessedPhoto processed;
        try
        {
            processed = images.Process(image);
        }
        catch (FormatException e)
        {
            return PhotoUploadResult.Invalid("photo", e.Message);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var takenAt = PlausibleTakenAt(info.TakenAt, now);

        // Konum gelmediyse (Android galeriden seçilen fotoğrafın konumunu gizliyor) çekilme anında
        // nerede olduğumuza kendi kaydettiğimiz yürüyüşlerden bakıyoruz. Konum gelip rotadan uzak çıktıysa
        // bunu yapmıyoruz: fotoğraf başka bir yerde çekilmiş, saatin denk gelmesi tesadüf.
        var photoLocation = target.IsNearTrail ? location : null;
        if (location is null && takenAt is { } t)
            photoLocation = await LocateFromMyWalksAsync(trailId, userId, t, ct);

        var photo = new TrailPhoto
        {
            Id = Guid.NewGuid(),
            TrailId = trailId,
            UserId = userId,
            Location = photoLocation,
            TakenAt = takenAt,
            Width = processed.Width,
            Height = processed.Height,
            CreatedAt = now,
            Image = new TrailPhotoImage { Full = processed.Full, Thumbnail = processed.Thumbnail }
        };
        await photos.AddAsync(photo, ct);
        await notifier.PhotoAddedAsync(trailId, target.OwnerId, userId, ct);

        return new PhotoUploadResult(ToResponse(photo, target.UserName, canDelete: true), false, []);
    }

    /// <summary>
    /// "Fotoğrafı çektiğim an neredeydim?" Önce bu rota (kendi yürüyüşümse), sonra o saatlerde kaydettiğim
    /// başka yürüyüşler: başkasının rotasını kayıt açıkken yürüdüysem yerim kendi kaydımdan bulunur.
    /// Başkasının rotasının saatleri kullanılmaz: o kişi orada başka bir gün yürümüş.
    /// Bulunan yer bu rotaya uzaksa (aynı saatte başka bir yerdeymişim) konum boş kalır.
    /// </summary>
    private async Task<Point?> LocateFromMyWalksAsync(Guid trailId, Guid userId, DateTime takenAt, CancellationToken ct)
    {
        var walks = await photos.GetWalksAroundAsync(userId, takenAt, ct);
        foreach (var walk in walks.OrderByDescending(w => w.TrailId == trailId))
        {
            if (PhotoTimeLocator.Locate(walk.Path, walk.Times, takenAt) is not { } point) continue;
            if (walk.TrailId == trailId || await photos.IsNearTrailAsync(trailId, point, MaxDistanceFromTrailMeters, ct))
                return point;
        }
        return null;
    }

    public async Task<IReadOnlyList<TrailPhotoResponse>?> ListAsync(Guid trailId, CancellationToken ct = default)
    {
        var access = await photos.GetTrailAccessAsync(trailId, ct);
        if (access is null || !CanSee(access)) return null;

        var me = currentUser.UserId;
        return (await photos.ListByTrailAsync(trailId, ct))
            .Select(p => ToResponse(p, p.User?.UserName ?? "", canDelete: me is { } id && (p.UserId == id || access.OwnerId == id)))
            .ToList();
    }

    public async Task<PhotoImage?> GetImageAsync(Guid photoId, bool thumbnail, CancellationToken ct = default)
    {
        var image = await photos.GetImageAsync(photoId, thumbnail, ct);
        return image is not null && CanSee(image.Access) ? new PhotoImage(image.Bytes) : null;
    }

    public Task<bool> DeleteAsync(Guid photoId, CancellationToken ct = default) =>
        photos.DeleteAsync(photoId, currentUser.RequireUserId(), ct);

    /// <summary>
    /// Telefonun saati yanlış olabilir: gelecekteki ya da dijital fotoğraf öncesi bir tarih "bilinmiyor" sayılır.
    /// </summary>
    public static DateTime? PlausibleTakenAt(DateTimeOffset? takenAt, DateTime nowUtc)
    {
        if (takenAt is not { } t) return null;
        var utc = t.UtcDateTime;
        return utc > nowUtc.AddMinutes(5) || utc.Year < 2000 ? null : utc;
    }

    /// <summary>Gizli rotanın fotoğraflarını sadece sahibi görür (rotanın kendisi gibi).</summary>
    private bool CanSee(TrailAccess access) => access.IsPublic || access.OwnerId == currentUser.UserId;

    private static TrailPhotoResponse ToResponse(TrailPhoto p, string userName, bool canDelete) => new(
        p.Id,
        p.TrailId,
        Latitude: p.Location?.Y,
        Longitude: p.Location?.X,
        p.TakenAt,
        p.Width,
        p.Height,
        p.CreatedAt,
        ImageUrl: $"/api/photos/{p.Id}",
        ThumbnailUrl: $"/api/photos/{p.Id}/thumb",
        userName,
        canDelete);
}
