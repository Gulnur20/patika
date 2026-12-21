using NetTopologySuite.Geometries;
using Patika.Application.Conditions;
using Patika.Domain.Entities;

namespace Patika.Application.Abstractions;

/// <summary>Silme kararı için: kim bildirdi, rota kimin, rota herkese açık mı.</summary>
public sealed record ConditionOwnership(Guid TrailId, Guid ReporterId, Guid TrailOwnerId, bool TrailIsPublic);

public interface ITrailConditionRepository
{
    /// <summary>Rotayı kim görebilir? Rota yoksa null.</summary>
    Task<TrailAccess?> GetTrailAccessAsync(Guid trailId, CancellationToken ct = default);

    /// <summary>Nokta rotanın çizgisine bu kadar metreden yakın mı?</summary>
    Task<bool> IsNearTrailAsync(Guid trailId, Point point, double maxDistanceMeters, CancellationToken ct = default);

    /// <summary>
    /// Aynı kullanıcının aynı rotada aynı türden bildirimi varsa onu tazeler (not, yer, tarihler), yoksa ekler.
    /// Aynı anda iki istek gelse de tek kayıt kalır. Kaydın id'sini döner.
    /// </summary>
    Task<Guid> UpsertAsync(TrailCondition condition, CancellationToken ct = default);

    /// <summary>Süresi dolmamış bildirimler, yeniden eskiye.</summary>
    Task<IReadOnlyList<TrailConditionResponse>> ListActiveAsync(Guid trailId, Guid trailOwnerId, Guid? currentUserId,
        DateTime nowUtc, int max, CancellationToken ct = default);

    Task<ConditionOwnership?> GetOwnershipAsync(Guid conditionId, CancellationToken ct = default);

    Task DeleteAsync(Guid conditionId, CancellationToken ct = default);
}
