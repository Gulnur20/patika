using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Patika.Application.LongTrails;
using Patika.Infrastructure.Persistence;

namespace Patika.Infrastructure.Repositories;

public sealed class LongTrailRepository(PatikaDbContext db, ILogger<LongTrailRepository> log) : ILongTrailRepository
{
    /// <summary>Etabın başı ve sonu yürüyüşe bu kadar yakın olmalı.</summary>
    private const double EndpointToleranceMeters = 300;

    /// <summary>Etabın çizgisi yürüyüşten en fazla bu kadar uzakta sayılır (GPS ve harita kayması).</summary>
    private const double CorridorMeters = 100;

    /// <summary>Etabın en az bu kadarı yürünmüş olmalı: küçük kestirmeler affedilir.</summary>
    private const double MinCoverage = 0.8;

    public async Task<IReadOnlyList<OsmStageRow>> ListOsmStagesAsync(CancellationToken ct = default) =>
        await db.Trails
            .AsNoTracking()
            .Where(t => t.OsmId != null && t.IsPublic)
            .Select(t => new OsmStageRow(t.Id, t.OsmId!.Value, t.OsmStage ?? 1, t.Title, t.Difficulty,
                t.DistanceMeters, t.ElevationGainMeters, t.HasElevation, t.EstimatedMinutes))
            .ToListAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, DateTime>> ListWalkedAsync(Guid userId, CancellationToken ct = default) =>
        await db.WalkedStages
            .AsNoTracking()
            .Where(w => w.UserId == userId)
            .ToDictionaryAsync(w => w.TrailId, w => w.WalkedAt, ct);

    public async Task<bool> MarkAsync(Guid userId, Guid trailId, DateTime walkedAtUtc, CancellationToken ct = default)
    {
        if (!await db.Trails.AnyAsync(t => t.Id == trailId && t.OsmId != null && t.IsPublic, ct)) return false;
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO walked_stages (user_id, trail_id, walked_at) VALUES ({userId}, {trailId}, {walkedAtUtc}) ON CONFLICT DO NOTHING", ct);
        return true;
    }

    public async Task UnmarkAsync(Guid userId, Guid trailId, CancellationToken ct = default) =>
        await db.WalkedStages.Where(w => w.UserId == userId && w.TrailId == trailId).ExecuteDeleteAsync(ct);

    public async Task<IReadOnlyList<string>> MarkCoveredByWalkAsync(Guid userId, Guid walkId, DateTime walkedAtUtc,
        CancellationToken ct = default)
    {
        try
        {
            // Önce başlangıç noktası (GiST indeksi) ve bitiş: çizgi karşılaştırması sadece kalan birkaç rota için.
            // Yürüyüş ~10 m sadeleştirilir: binlerce GPS noktasının çevresini çizmek gereksiz yavaş.
            return await db.Database.SqlQuery<string>(
                $"""
                WITH walk AS MATERIALIZED (
                    SELECT path, ST_Buffer(ST_Simplify(ST_Force2D(path::geometry), 0.0001, true)::geography, {CorridorMeters})::geometry AS zone
                    FROM trails WHERE id = {walkId}
                ), near AS MATERIALIZED (
                    SELECT s.id, s.title, s.osm_id, s.osm_stage, ST_Force2D(s.path::geometry) AS line, walk.zone
                    FROM walk
                    JOIN trails s ON ST_DWithin(s.start_point, walk.path, {EndpointToleranceMeters})
                    WHERE s.osm_id IS NOT NULL AND s.is_public
                      AND ST_DWithin(ST_EndPoint(s.path::geometry)::geography, walk.path, {EndpointToleranceMeters})
                ), added AS (
                    INSERT INTO walked_stages (user_id, trail_id, walked_at)
                    SELECT {userId}, id, {walkedAtUtc} FROM near
                    WHERE ST_Length(ST_Intersection(line, zone)) >= {MinCoverage} * ST_Length(line)
                    ON CONFLICT DO NOTHING
                    RETURNING trail_id
                )
                SELECT near.title AS "Value" FROM added JOIN near ON near.id = added.trail_id
                ORDER BY near.osm_id, near.osm_stage
                """).ToListAsync(ct);
        }
        catch (PostgresException e)
        {
            log.LogError(e, "Yürüyüşün geçtiği etaplar işaretlenemedi ({WalkId})", walkId);
            return [];
        }
    }
}
