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
    /// Rota bu kullanıcınınsa kaç fotoğrafı olduğu ve verilen konumun rotaya yakın olup olmadığı
    /// (tek sorguda). Rota yoksa ya da başkasınınsa null.
    /// </summary>
    Task<PhotoUploadTarget?> GetUploadTargetAsync(Guid trailId, Guid userId, Point? location, double maxDistanceMeters,
        CancellationToken ct = default);

    /// <summary>
    /// Rotanın çizgisi ve noktalarının saatleri. Noktaların saati saklanmamışsa (ör. OSM rotası) ya da
    /// rota yoksa null. Sadece konumu bilinmeyen fotoğraf eklenirken okunur.
    /// </summary>
    Task<TrailTimeline?> GetTimelineAsync(Guid trailId, CancellationToken ct = default);

    /// <summary>Fotoğrafı resmiyle (photo.Image) birlikte kaydeder.</summary>
    Task AddAsync(TrailPhoto photo, CancellationToken ct = default);

    /// <summary>Rotayı kim görebilir? Rota yoksa null. (Rotanın binlerce noktası okunmaz.)</summary>
    Task<TrailAccess?> GetTrailAccessAsync(Guid trailId, CancellationToken ct = default);

    /// <summary>Rotanın fotoğrafları, çekilme sırasıyla. Resim baytları okunmaz.</summary>
    Task<IReadOnlyList<TrailPhoto>> ListByTrailAsync(Guid trailId, CancellationToken ct = default);

    /// <summary>Resmin baytları ve ait olduğu rotanın erişim bilgisi. Fotoğraf yoksa null.</summary>
    Task<PhotoImageData?> GetImageAsync(Guid photoId, bool thumbnail, CancellationToken ct = default);

    /// <summary>Fotoğrafı siler ama sadece rotanın sahibi o kullanıcıysa. Silindiyse true.</summary>
    Task<bool> DeleteOwnedAsync(Guid photoId, Guid userId, CancellationToken ct = default);
}

public sealed record PhotoUploadTarget(int PhotoCount, bool IsNearTrail);

public sealed record TrailTimeline(LineString Path, DateTime[] Times);

public sealed record TrailAccess(Guid OwnerId, bool IsPublic);

public sealed record PhotoImageData(byte[] Bytes, TrailAccess Access);
