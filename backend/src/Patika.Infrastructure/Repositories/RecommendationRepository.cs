using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using Patika.Application.Abstractions;
using Patika.Application.Recommendations;
using Patika.Application.Trails;
using Patika.Infrastructure.Persistence;

namespace Patika.Infrastructure.Repositories;

public sealed class RecommendationRepository(PatikaDbContext db) : IRecommendationRepository
{
    public async Task<IReadOnlyList<WalkSample>> ListRecentWalksAsync(Guid userId, int max, CancellationToken ct = default) =>
        await db.Trails.AsNoTracking()
            .Where(t => t.UserId == userId && !t.IsPlanned)
            .OrderByDescending(t => t.CreatedAt)
            .Take(max)
            .Select(t => new WalkSample(t.DistanceMeters, t.ElevationGainMeters, t.HasElevation))
            .ToListAsync(ct);

    public Task<Point?> GetLastWalkStartAsync(Guid userId, CancellationToken ct = default) =>
        db.Trails.AsNoTracking()
            .Where(t => t.UserId == userId && !t.IsPlanned)
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => (Point?)t.StartPoint)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<RecommendationCandidate>> ListCandidatesAsync(Point here, double radiusMeters, Guid? excludeUserId,
        int max, CancellationToken ct = default)
    {
        // ST_DWithin: start_point üzerindeki GiST indeksiyle sadece yarıçap içindeki rotalar okunur.
        var source = db.Trails.Where(t => t.IsPublic && t.StartPoint.IsWithinDistance(here, radiusMeters));
        if (excludeUserId is { } me)
            source = source.Where(t => t.UserId != me && !db.TrailReviews.Any(r => r.TrailId == t.Id && r.UserId == me));

        var rows = await source
            .AsNoTracking()
            .Select(t => new
            {
                t.Id, t.Title, t.Difficulty, t.DistanceMeters, t.ElevationGainMeters, t.HasElevation,
                t.EstimatedMinutes, t.DurationSeconds, t.StartPoint, t.IsPublic, t.CreatedAt, t.IsPlanned,
                OwnerUserName = t.User!.UserName,
                DistanceFromYou = t.StartPoint.Distance(here),
                ReviewCount = db.TrailReviews.Count(r => r.TrailId == t.Id),
                AverageRating = db.TrailReviews.Where(r => r.TrailId == t.Id).Average(r => (double?)r.Rating)
            })
            .OrderBy(r => r.DistanceFromYou)
            .ThenBy(r => r.Id)
            .Take(max)
            .ToListAsync(ct);

        return rows
            .Select(r => new RecommendationCandidate(
                new TrailSummaryResponse(
                    r.Id, r.Title, r.Difficulty, r.DistanceMeters, r.ElevationGainMeters, r.HasElevation, r.EstimatedMinutes, r.DurationSeconds,
                    StartLatitude: r.StartPoint.Y,
                    StartLongitude: r.StartPoint.X,
                    r.IsPublic, r.OwnerUserName, r.CreatedAt,
                    DistanceFromYouMeters: Math.Round(r.DistanceFromYou),
                    IsPlanned: r.IsPlanned),
                r.DistanceFromYou,
                r.AverageRating is { } avg ? Math.Round(avg, 1) : null,
                r.ReviewCount))
            .ToList();
    }
}
