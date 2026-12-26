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

    /// <summary>
    /// Yıllık özet için: previousStartUtc..endUtc arasındaki yürüyüşlerin hafif satırları (geçen yıl karşılaştırma
    /// için), ayrıca startUtc..endUtc arasındaki en uzun ve en çok tırmanılan yürüyüş.
    /// </summary>
    Task<OwnerYearData> GetOwnerYearDataAsync(Guid userId, DateTime previousStartUtc, DateTime startUtc, DateTime endUtc,
        CancellationToken ct = default);

    /// <summary>Kullanıcının süresi bilinen en son yürüyüşleri (kişisel hız için), en yeni önce.</summary>
    Task<IReadOnlyList<PaceWalk>> ListRecentPacesAsync(Guid userId, int minEstimatedMinutes, int take, CancellationToken ct = default);

    /// <summary>
    /// "Aynı rotayı daha önce yürüdüm mü?" için adaylar: kullanıcının başlangıcı yakın, uzunluğu bu aralıkta,
    /// süresi bilinen yürüyüşleri (planlananlar ve verilen rota hariç). Asıl karşılaştırma RouteMatcher'da.
    /// </summary>
    Task<IReadOnlyList<RouteCandidate>> ListRouteCandidatesAsync(Guid userId, Guid excludeTrailId, NetTopologySuite.Geometries.Point start,
        double startRadiusMeters, double minLengthMeters, double maxLengthMeters, CancellationToken ct = default);

    /// <summary>Kullanıcının bütün rotalarının çizgisi ve uzunluğu (ısı haritası için), eskiden yeniye.</summary>
    Task<IReadOnlyList<HeatmapWalk>> ListOwnerPathsAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Rotanın adını, açıklamasını, zorluğunu ve gizliliğini değiştirir; sadece sahibi o kullanıcıysa. Değiştiyse true.</summary>
    Task<bool> UpdateOwnedDetailsAsync(Guid id, Guid userId, TrailDetailsUpdate update, CancellationToken ct = default);

    /// <summary>Rotayı siler ama sadece sahibi o kullanıcıysa. Silindiyse true.</summary>
    Task<bool> DeleteOwnedAsync(Guid id, Guid userId, CancellationToken ct = default);

    /// <summary>Rotayı kim görebilir? Rota yoksa null. (Rotanın binlerce noktası okunmaz.)</summary>
    Task<TrailAccess?> GetAccessAsync(Guid id, CancellationToken ct = default);

    /// <summary>Rotanın başlangıç noktası ve kimin görebileceği. Rota yoksa null.</summary>
    Task<TrailStart?> GetStartAsync(Guid id, CancellationToken ct = default);

    Task<bool> IsFavoriteAsync(Guid trailId, Guid userId, CancellationToken ct = default);

    /// <summary>Favorilere ekler. Zaten ekliyse bir şey yapmaz (iki kez basmak hata değil).</summary>
    Task AddFavoriteAsync(Guid trailId, Guid userId, DateTime nowUtc, CancellationToken ct = default);

    /// <summary>Favorilerden çıkarır. Zaten yoksa bir şey yapmaz.</summary>
    Task RemoveFavoriteAsync(Guid trailId, Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Kullanıcının favorileri, son eklenen önce. Sonradan gizlenen başkasının rotası listede görünmez
    /// (favori kaydı durur, sahibi tekrar herkese açarsa geri gelir).
    /// </summary>
    Task<PagedResult<TrailSummaryResponse>> ListFavoritesAsync(Guid userId, TrailListQuery query, CancellationToken ct = default);
}

public sealed record TrailStart(TrailAccess Access, double Latitude, double Longitude);
