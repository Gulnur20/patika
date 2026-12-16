using Patika.Application.Trails;
using Patika.Domain.Entities;

namespace Patika.Application.Abstractions;

/// <summary>
/// Rotaları kaydetme/okuma "sözleşmesi". Application katmanı veritabanının
/// PostgreSQL olduğunu bilmez; gerçek kodu Infrastructure yazar.
/// </summary>
public interface ITrailRepository
{
    Task AddAsync(Trail trail, CancellationToken ct = default);
    Task<Trail?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Herkese açık rotalar, en yeniden eskiye.</summary>
    Task<PagedResult<TrailSummaryResponse>> ListPublicAsync(TrailListQuery query, CancellationToken ct = default);

    /// <summary>Bir kullanıcının gizliler dahil tüm rotaları, en yeniden eskiye.</summary>
    Task<PagedResult<TrailSummaryResponse>> ListByOwnerAsync(Guid userId, TrailListQuery query, CancellationToken ct = default);

    /// <summary>Adında aranan kelime geçen (ya da ona çok benzeyen) herkese açık rotalar, en iyi eşleşen önce.</summary>
    Task<PagedResult<TrailSummaryResponse>> SearchByNameAsync(TrailNameSearchQuery query, CancellationToken ct = default);

    /// <summary>Konuma yakın herkese açık rotalar, en yakından uzağa. Sorgu önceden doğrulanmış olmalı.</summary>
    Task<PagedResult<TrailSummaryResponse>> SearchNearbyAsync(TrailNearbyQuery query, CancellationToken ct = default);

    /// <summary>
    /// Kullanıcının tüm zamanlar toplamı ve en uzun rotası (veritabanında hesaplanır),
    /// ayrıca sinceUtc'den sonraki rotaların hafif satırları (aylık grafik için).
    /// </summary>
    Task<OwnerStatsData> GetOwnerStatsAsync(Guid userId, DateTime sinceUtc, CancellationToken ct = default);

    /// <summary>Rotanın adını, açıklamasını, zorluğunu ve gizliliğini değiştirir; sadece sahibi o kullanıcıysa. Değiştiyse true.</summary>
    Task<bool> UpdateOwnedDetailsAsync(Guid id, Guid userId, TrailDetailsUpdate update, CancellationToken ct = default);

    /// <summary>Rotayı siler ama sadece sahibi o kullanıcıysa. Silindiyse true.</summary>
    Task<bool> DeleteOwnedAsync(Guid id, Guid userId, CancellationToken ct = default);
}
