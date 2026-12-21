using Microsoft.EntityFrameworkCore;
using Patika.Application.Abstractions;
using Patika.Application.Lists;
using Patika.Application.Trails;
using Patika.Domain.Entities;
using Patika.Infrastructure.Persistence;

namespace Patika.Infrastructure.Repositories;

public sealed class TrailListRepository(PatikaDbContext db) : ITrailListRepository
{
    public async Task<IReadOnlyList<TrailListSummary>> ListByOwnerAsync(Guid ownerId, bool onlyPublic, Guid? viewerId,
        Guid? containsTrailId, CancellationToken ct = default) =>
        // Sıralama projeksiyondan önce: EF, record'un özelliğine göre sıralamayı SQL'e çeviremiyor.
        await Summaries(db.TrailLists
                .Where(l => l.UserId == ownerId && (!onlyPublic || l.IsPublic))
                .OrderByDescending(l => l.UpdatedAt).ThenBy(l => l.Id), viewerId, containsTrailId)
            .ToListAsync(ct);

    public Task<int> CountByOwnerAsync(Guid ownerId, CancellationToken ct = default) =>
        db.TrailLists.CountAsync(l => l.UserId == ownerId, ct);

    public Task<TrailList?> GetAsync(Guid listId, CancellationToken ct = default) =>
        db.TrailLists.AsNoTracking().FirstOrDefaultAsync(l => l.Id == listId, ct);

    public Task<TrailListSummary?> GetSummaryAsync(Guid listId, Guid? viewerId, CancellationToken ct = default) =>
        Summaries(db.TrailLists.Where(l => l.Id == listId), viewerId, null).FirstOrDefaultAsync(ct);

    // Sayı sadece bakanın görebildiği rotalar: listeye eklenmiş rota sonradan gizlenirse başkalarına sayılmaz.
    private static IQueryable<TrailListSummary> Summaries(IQueryable<TrailList> source, Guid? viewerId, Guid? containsTrailId) =>
        source.AsNoTracking().Select(l => new TrailListSummary(
            l.Id, l.Title, l.Description, l.IsPublic, l.User!.UserName,
            l.Items.Count(i => i.Trail!.IsPublic || i.Trail.UserId == viewerId),
            l.UpdatedAt,
            containsTrailId == null ? null : l.Items.Any(i => i.TrailId == containsTrailId)));

    public async Task<IReadOnlyList<TrailSummaryResponse>> ListTrailsAsync(Guid listId, Guid? viewerId, int max,
        CancellationToken ct = default) =>
        await TrailRepository.ToSummariesAsync(db.TrailListItems
            .Where(i => i.ListId == listId && (i.Trail!.IsPublic || i.Trail.UserId == viewerId))
            .OrderByDescending(i => i.AddedAt)
            .ThenBy(i => i.TrailId)
            .Take(max)
            .Select(i => i.Trail!), ct);

    public async Task AddAsync(TrailList list, CancellationToken ct = default)
    {
        db.TrailLists.Add(list);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    public async Task UpdateAsync(Guid listId, string title, string? description, bool isPublic, DateTime nowUtc,
        CancellationToken ct = default) =>
        await db.TrailLists.Where(l => l.Id == listId).ExecuteUpdateAsync(s => s
            .SetProperty(l => l.Title, title)
            .SetProperty(l => l.Description, description)
            .SetProperty(l => l.IsPublic, isPublic)
            .SetProperty(l => l.UpdatedAt, nowUtc), ct);

    // Liste silinince içindeki kayıtlar da silinir (cascade); rotaların kendisine dokunulmaz.
    public async Task DeleteAsync(Guid listId, CancellationToken ct = default) =>
        await db.TrailLists.Where(l => l.Id == listId).ExecuteDeleteAsync(ct);

    public Task<int> CountItemsAsync(Guid listId, CancellationToken ct = default) =>
        db.TrailListItems.CountAsync(i => i.ListId == listId, ct);

    public async Task<bool> AddTrailAsync(Guid listId, Guid trailId, DateTime nowUtc, CancellationToken ct = default)
    {
        var added = await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO trail_list_items (list_id, trail_id, added_at) VALUES ({listId}, {trailId}, {nowUtc}) ON CONFLICT DO NOTHING",
            ct) > 0;
        if (added) await Touch(listId, nowUtc, ct);
        return added;
    }

    public async Task RemoveTrailAsync(Guid listId, Guid trailId, DateTime nowUtc, CancellationToken ct = default)
    {
        if (await db.TrailListItems.Where(i => i.ListId == listId && i.TrailId == trailId).ExecuteDeleteAsync(ct) > 0)
            await Touch(listId, nowUtc, ct);
    }

    private Task<int> Touch(Guid listId, DateTime nowUtc, CancellationToken ct) =>
        db.TrailLists.Where(l => l.Id == listId).ExecuteUpdateAsync(s => s.SetProperty(l => l.UpdatedAt, nowUtc), ct);

    public async Task<Guid?> FindUserIdAsync(string userName, CancellationToken ct = default)
    {
        var key = User.Normalize(userName);
        return await db.Users.Where(u => u.NormalizedUserName == key).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(ct);
    }
}
