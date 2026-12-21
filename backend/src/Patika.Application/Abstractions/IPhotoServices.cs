using NetTopologySuite.Geometries;
using Patika.Domain.Entities;

namespace Patika.Application.Abstractions;

/// <summary>
/// Yüklenen resmi güvenli ve küçük bir JPEG'e çevirir. Application katmanı hangi resim
/// kütüphanesinin kullanıldığını bilmez; gerçek kodu Infrastructure yazar.
/// </summary>
public interface IImageProcessor
{
    /// <summary>Resim okunamazsa ya da çok büyükse anlaşılır mesajlı <see cref="FormatException"/> fırlatır.</summary>
    ProcessedPhoto Process(Stream image);
}

/// <summary>Dik çevrilmiş, küçültülmüş, bilgileri (EXIF) silinmiş JPEG'ler.</summary>
public sealed record ProcessedPhoto(byte[] Full, byte[] Thumbnail, int Width, int Height);

public interface ITrailPhotoRepository
{
    /// <summary>
    /// Kullanıcı bu rotayı görebiliyorsa (herkese açık ya da kendi rotası) fotoğraf sayıları, rotanın sahibi,
    /// kullanıcının adı ve verilen konumun rotaya yakın olup olmadığı (tek sorguda). Rota yoksa ya da
    /// başkasının gizli rotasıysa null.
    /// </summary>
    Task<PhotoUploadTarget?> GetUploadTargetAsync(Guid trailId, Guid userId, Point? location, double maxDistanceMeters,
        CancellationToken ct = default);

    /// <summary>
    /// Kullanıcının o ana yakın kaydettiği yürüyüşleri: çizgisi ve noktalarının saatleri (saatsiz rotalar hariç).
    /// "O an neredeydim?" sorusu bunlara sorulur. Sadece konumu bilinmeyen fotoğraf eklenirken okunur.
    /// </summary>
    Task<IReadOnlyList<TrailTimeline>> GetWalksAroundAsync(Guid userId, DateTime momentUtc, CancellationToken ct = default);

    /// <summary>Nokta rotanın çizgisine verilen mesafeden yakın mı?</summary>
    Task<bool> IsNearTrailAsync(Guid trailId, Point point, double maxDistanceMeters, CancellationToken ct = default);

    /// <summary>Fotoğrafı resmiyle (photo.Image) birlikte kaydeder.</summary>
    Task AddAsync(TrailPhoto photo, CancellationToken ct = default);

    /// <summary>Rotayı kim görebilir? Rota yoksa null. (Rotanın binlerce noktası okunmaz.)</summary>
    Task<TrailAccess?> GetTrailAccessAsync(Guid trailId, CancellationToken ct = default);

    /// <summary>Rotanın fotoğrafları (ekleyenleriyle: photo.User), çekilme sırasıyla. Resim baytları okunmaz.</summary>
    Task<IReadOnlyList<TrailPhoto>> ListByTrailAsync(Guid trailId, CancellationToken ct = default);

    /// <summary>Resmin baytları ve ait olduğu rotanın erişim bilgisi. Fotoğraf yoksa null.</summary>
    Task<PhotoImageData?> GetImageAsync(Guid photoId, bool thumbnail, CancellationToken ct = default);

    /// <summary>
    /// Fotoğrafı siler ama sadece kullanıcı onu ekleyen ya da rotanın sahibiyse. Silindiyse true.
    /// </summary>
    Task<bool> DeleteAsync(Guid photoId, Guid userId, CancellationToken ct = default);
}

/// <param name="TrailPhotoCount">Rotadaki bütün fotoğraflar.</param>
/// <param name="MyPhotoCount">Bu kullanıcının bu rotaya eklediği fotoğraflar.</param>
public sealed record PhotoUploadTarget(
    Guid OwnerId, string UserName, int TrailPhotoCount, int MyPhotoCount, bool IsNearTrail);

public sealed record TrailTimeline(Guid TrailId, LineString Path, DateTime[] Times);

public sealed record TrailAccess(Guid OwnerId, bool IsPublic);

public sealed record PhotoImageData(byte[] Bytes, TrailAccess Access);
