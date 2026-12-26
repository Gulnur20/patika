using Microsoft.EntityFrameworkCore;
using Patika.Application.Osm;
using Patika.Application.Points;
using Patika.Domain.Entities;
using Patika.Infrastructure.Persistence;

namespace Patika.Infrastructure.Repositories;

public sealed class MapPointRepository(PatikaDbContext db) : IMapPointRepository
{
    public async Task ReplaceAreaAsync(BoundingBox area, IReadOnlyCollection<MapPoint> points, CancellationToken ct = default)
    {
        var refs = points.Select(p => p.OsmRef).ToArray();
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Alanın içindekiler + aynı kimlikliler: kare sınırındaki bir kamp alanı komşu kareden de gelmiş olabilir.
        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM map_points
            WHERE osm_ref = ANY({refs})
               OR location::geometry && ST_MakeEnvelope({area.West}, {area.South}, {area.East}, {area.North}, 4326)
            """, ct);

        db.MapPoints.AddRange(points);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        db.ChangeTracker.Clear(); // onlarca kare art arda aktarılırken bellekte birikmesin
    }

    public async Task<IReadOnlyList<MapPointResponse>> ListNearTrailAsync(Guid trailId, double maxDistanceMeters, int max,
        CancellationToken ct = default)
    {
        var rows = await (
                from t in db.Trails
                where t.Id == trailId
                from p in db.MapPoints
                where p.Location.IsWithinDistance(t.Path, maxDistanceMeters)
                let distance = p.Location.Distance(t.Path)
                orderby distance, p.OsmRef
                select new { p.OsmRef, p.Kind, p.Name, p.IsDrinkable, p.Location, Distance = distance })
            .AsNoTracking()
            .Take(max)
            .ToListAsync(ct);

        return rows.Select(r => new MapPointResponse(
                r.OsmRef, r.Kind, r.Name, r.IsDrinkable, r.Location.Y, r.Location.X, Math.Round(r.Distance)))
            .ToList();
    }

    public async Task<IReadOnlyList<BoundingBox>> ListTrailTilesAsync(CancellationToken ct = default)
    {
        // ±0.005° (~500 m): kare kenarından geçen rotanın yan karedeki noktaları da gelsin.
        var tiles = await db.Database.SqlQuery<TileCorner>(
            $"""
            SELECT DISTINCT floor(ST_Y(g.geom) + dy.d)::int AS south, floor(ST_X(g.geom) + dx.d)::int AS west
            FROM trails t
            CROSS JOIN LATERAL ST_DumpPoints(t.path::geometry) g
            CROSS JOIN (VALUES (-0.005), (0.005)) dy(d)
            CROSS JOIN (VALUES (-0.005), (0.005)) dx(d)
            """).ToListAsync(ct);
        return tiles.OrderBy(t => t.South).ThenBy(t => t.West)
            .Select(t => new BoundingBox(t.South, t.West, t.South + 1, t.West + 1))
            .ToList();
    }

    private sealed record TileCorner(int South, int West);
}
