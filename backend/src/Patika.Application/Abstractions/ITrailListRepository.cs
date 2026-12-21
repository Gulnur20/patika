using Patika.Application.Lists;
using Patika.Application.Trails;
using Patika.Domain.Entities;

namespace Patika.Application.Abstractions;

public interface ITrailListRepository
{
    /// <summary>Listeler, son güncellenen önce. Sayılar viewerId'nin görebildiği rotalarla.</summary>
    /// <param name="containsTrailId">Verilirse her listede bu rota var mı (rota kartındaki "Listeye ekle" için).</param>
    Task<IReadOnlyList<TrailListSummary>> ListByOwnerAsync(Guid ownerId, bool onlyPublic, Guid? viewerId,
        Guid? containsTrailId, CancellationToken ct = default);

    Task<int> CountByOwnerAsync(Guid ownerId, CancellationToken ct = default);

    Task<TrailList?> GetAsync(Guid listId, CancellationToken ct = default);

    Task<TrailListSummary?> GetSummaryAsync(Guid listId, Guid? viewerId, CancellationToken ct = default);

    /// <summary>Listedeki, viewerId'nin görebildiği rotalar; son eklenen önce.</summary>
    Task<IReadOnlyList<TrailSummaryResponse>> ListTrailsAsync(Guid listId, Guid? viewerId, int max, CancellationToken ct = default);

    Task AddAsync(TrailList list, CancellationToken ct = default);

    Task UpdateAsync(Guid listId, string title, string? description, bool isPublic, DateTime nowUtc, CancellationToken ct = default);

    Task DeleteAsync(Guid listId, CancellationToken ct = default);

    Task<int> CountItemsAsync(Guid listId, CancellationToken ct = default);

    /// <summary>Zaten varsa bir şey yapmaz (iki kez eklemek tek kayıt). Eklendiyse true.</summary>
    Task<bool> AddTrailAsync(Guid listId, Guid trailId, DateTime nowUtc, CancellationToken ct = default);

    Task RemoveTrailAsync(Guid listId, Guid trailId, DateTime nowUtc, CancellationToken ct = default);

    Task<Guid?> FindUserIdAsync(string userName, CancellationToken ct = default);
}
