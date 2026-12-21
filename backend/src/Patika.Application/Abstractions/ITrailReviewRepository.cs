using Patika.Application.Reviews;

namespace Patika.Application.Abstractions;

public interface ITrailReviewRepository
{
    /// <summary>Rotayı kim görebilir? Rota yoksa null.</summary>
    Task<TrailAccess?> GetTrailAccessAsync(Guid trailId, CancellationToken ct = default);

    /// <summary>
    /// Yorum yoksa ekler, varsa yıldızı ve metni günceller (aynı anda iki istek gelse de tek kayıt).
    /// Yeni eklendiyse true: bildirim sadece ilk yorumda gider, düzenlemede gitmez.
    /// </summary>
    Task<bool> UpsertAsync(Guid trailId, Guid userId, int rating, string? text, DateTime nowUtc, CancellationToken ct = default);

    /// <summary>Kullanıcının yorumunu siler. Yoksa bir şey yapmaz.</summary>
    Task DeleteAsync(Guid trailId, Guid userId, CancellationToken ct = default);

    /// <summary>Ortalama, sayı, son güncellenenden başlayarak bir sayfa yorum ve (varsa) kullanıcının kendi yorumu.</summary>
    Task<TrailReviewsResponse> ListAsync(Guid trailId, Guid? currentUserId, int page, int pageSize, CancellationToken ct = default);
}
