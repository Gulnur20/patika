using Microsoft.EntityFrameworkCore;
using Patika.Application.Abstractions;
using Patika.Application.Trails;
using Patika.Domain.Entities;
using Patika.Infrastructure.Persistence;

namespace Patika.Infrastructure.Repositories;

public sealed class TrailRepository(PatikaDbContext db) : ITrailRepository
{
    public async Task AddAsync(Trail trail, CancellationToken ct = default)
    {
        db.Trails.Add(trail);
        await db.SaveChangesAsync(ct);
    }

    public Task<Trail?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Trails
          .AsNoTracking()
          .Include(t => t.User)
          .FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<PagedResult<TrailSummaryResponse>> ListPublicAsync(TrailListQuery query, CancellationToken ct = default) =>
        ToPageAsync(db.Trails.Where(t => t.IsPublic), query, ct);

    public Task<PagedResult<TrailSummaryResponse>> ListByOwnerAsync(Guid userId, TrailListQuery query, CancellationToken ct = default) =>
        ToPageAsync(db.Trails.Where(t => t.UserId == userId), query, ct);

    private static async Task<PagedResult<TrailSummaryResponse>> ToPageAsync(
        IQueryable<Trail> source, TrailListQuery query, CancellationToken ct)
    {
        var total = await source.CountAsync(ct);

        // Sadece listede gereken sütunları çekiyoruz. "path" sütunu (binlerce nokta) hiç okunmuyor.
        var rows = await source
            .AsNoTracking()
            .OrderByDescending(t => t.CreatedAt)
            .ThenBy(t => t.Id) // aynı anda oluşturulanlar sayfalar arasında karışmasın
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(t => new
            {
                t.Id, t.Title, t.Difficulty, t.DistanceMeters, t.ElevationGainMeters,
                t.EstimatedMinutes, t.StartPoint, t.IsPublic, t.CreatedAt,
                OwnerUserName = t.User!.UserName
            })
            .ToListAsync(ct);

        var items = rows
            .Select(r => new TrailSummaryResponse(
                r.Id, r.Title, r.Difficulty, r.DistanceMeters, r.ElevationGainMeters, r.EstimatedMinutes,
                StartLatitude: r.StartPoint.Y,
                StartLongitude: r.StartPoint.X,
                r.IsPublic, r.OwnerUserName, r.CreatedAt))
            .ToList();

        return new PagedResult<TrailSummaryResponse>(items, query.Page, query.PageSize, total);
    }
}
