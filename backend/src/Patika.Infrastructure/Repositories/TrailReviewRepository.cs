using Microsoft.EntityFrameworkCore;
using Patika.Application.Abstractions;
using Patika.Application.Reviews;
using Patika.Infrastructure.Persistence;

namespace Patika.Infrastructure.Repositories;

public sealed class TrailReviewRepository(PatikaDbContext db) : ITrailReviewRepository
{
    public Task<TrailAccess?> GetTrailAccessAsync(Guid trailId, CancellationToken ct = default) =>
        db.Trails
          .Where(t => t.Id == trailId)
          .Select(t => new TrailAccess(t.UserId, t.IsPublic))
          .FirstOrDefaultAsync(ct);

    public async Task<bool> UpsertAsync(Guid trailId, Guid userId, int rating, string? text, DateTime nowUtc,
        CancellationToken ct = default)
    {
        // Önce oku sonra yaz yerine tek komut: aynı anda iki gönderimde "zaten var" hatası olmaz.
        // Değerler parametre olarak gider (SQL enjeksiyonu yok); created_at güncellemede değişmez.
        // Dönen id bizim ürettiğimizse satır yeni eklendi; güncellemede eski id döner.
        var newId = Guid.NewGuid();
        var ids = await db.Database.SqlQuery<Guid>(
            $"""
            INSERT INTO trail_reviews (id, trail_id, user_id, rating, text, created_at, updated_at)
            VALUES ({newId}, {trailId}, {userId}, {rating}, {text}, {nowUtc}, {nowUtc})
            ON CONFLICT (trail_id, user_id)
            DO UPDATE SET rating = EXCLUDED.rating, text = EXCLUDED.text, updated_at = EXCLUDED.updated_at
            RETURNING id AS "Value"
            """).ToListAsync(ct);
        return ids.Single() == newId;
    }

    public async Task DeleteAsync(Guid trailId, Guid userId, CancellationToken ct = default) =>
        await db.TrailReviews.Where(r => r.TrailId == trailId && r.UserId == userId).ExecuteDeleteAsync(ct);

    public async Task<TrailReviewsResponse> ListAsync(Guid trailId, Guid? currentUserId, int page, int pageSize,
        CancellationToken ct = default)
    {
        var ofTrail = db.TrailReviews.AsNoTracking().Where(r => r.TrailId == trailId);

        // Sayı ve ortalama tek sorguda.
        var summary = await ofTrail
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Average = g.Average(r => (double)r.Rating) })
            .FirstOrDefaultAsync(ct);

        var items = await ofTrail
            .OrderByDescending(r => r.UpdatedAt)
            .ThenBy(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new TrailReviewResponse(
                r.Id, r.User!.UserName, r.Rating, r.Text, r.CreatedAt, r.UpdatedAt, r.UserId == currentUserId))
            .ToListAsync(ct);

        var mine = currentUserId is { } userId
            ? await ofTrail
                .Where(r => r.UserId == userId)
                .Select(r => new TrailReviewResponse(
                    r.Id, r.User!.UserName, r.Rating, r.Text, r.CreatedAt, r.UpdatedAt, true))
                .FirstOrDefaultAsync(ct)
            : null;

        return new TrailReviewsResponse(
            summary is null ? null : Math.Round(summary.Average, 1),
            summary?.Count ?? 0,
            mine,
            items,
            page,
            pageSize);
    }
}
