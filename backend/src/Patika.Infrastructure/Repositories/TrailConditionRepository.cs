using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using Patika.Application.Abstractions;
using Patika.Application.Conditions;
using Patika.Domain.Entities;
using Patika.Infrastructure.Persistence;

namespace Patika.Infrastructure.Repositories;

public sealed class TrailConditionRepository(PatikaDbContext db) : ITrailConditionRepository
{
    public Task<TrailAccess?> GetTrailAccessAsync(Guid trailId, CancellationToken ct = default) =>
        db.Trails
          .Where(t => t.Id == trailId)
          .Select(t => new TrailAccess(t.UserId, t.IsPublic))
          .FirstOrDefaultAsync(ct);

    // ST_DWithin(path, @nokta, metre): rota çizgisine en yakın yerden ölçülür.
    public Task<bool> IsNearTrailAsync(Guid trailId, Point point, double maxDistanceMeters, CancellationToken ct = default) =>
        db.Trails.AnyAsync(t => t.Id == trailId && t.Path.IsWithinDistance(point, maxDistanceMeters), ct);

    public async Task<Guid> UpsertAsync(TrailCondition c, CancellationToken ct = default)
    {
        // Tek komut: varsa tazelenir (id aynı kalır), yoksa eklenir. Değerler parametre olarak gider.
        var ids = await db.Database.SqlQuery<Guid>(
            $"""
            INSERT INTO trail_conditions (id, trail_id, user_id, type, note, location, created_at, expires_at)
            VALUES ({c.Id}, {c.TrailId}, {c.UserId}, {(int)c.Type}, {c.Note}, {c.Location}, {c.CreatedAt}, {c.ExpiresAt})
            ON CONFLICT (trail_id, user_id, type)
            DO UPDATE SET note = EXCLUDED.note, location = EXCLUDED.location,
                          created_at = EXCLUDED.created_at, expires_at = EXCLUDED.expires_at
            RETURNING id AS "Value"
            """).ToListAsync(ct);
        return ids.Single();
    }

    public async Task<IReadOnlyList<TrailConditionResponse>> ListActiveAsync(Guid trailId, Guid trailOwnerId,
        Guid? currentUserId, DateTime nowUtc, int max, CancellationToken ct = default)
    {
        var rows = await db.TrailConditions
            .AsNoTracking()
            .Where(c => c.TrailId == trailId && c.ExpiresAt > nowUtc)
            .OrderByDescending(c => c.CreatedAt)
            .Take(max)
            .Select(c => new
            {
                c.Id, c.Type, c.Note, UserName = c.User!.UserName, c.UserId, c.CreatedAt, c.ExpiresAt, c.Location
            })
            .ToListAsync(ct);

        return rows.Select(r => new TrailConditionResponse(
                r.Id, r.Type, r.Note, r.UserName, r.CreatedAt, r.ExpiresAt,
                r.Location?.Y, r.Location?.X, // NTS: X = boylam, Y = enlem
                currentUserId is { } me && (r.UserId == me || trailOwnerId == me)))
            .ToList();
    }

    public Task<ConditionOwnership?> GetOwnershipAsync(Guid conditionId, CancellationToken ct = default) =>
        db.TrailConditions
          .Where(c => c.Id == conditionId)
          .Select(c => new ConditionOwnership(c.TrailId, c.UserId, c.Trail!.UserId, c.Trail.IsPublic))
          .FirstOrDefaultAsync(ct);

    public async Task DeleteAsync(Guid conditionId, CancellationToken ct = default) =>
        await db.TrailConditions.Where(c => c.Id == conditionId).ExecuteDeleteAsync(ct);
}
