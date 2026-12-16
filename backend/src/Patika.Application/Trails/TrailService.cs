using NetTopologySuite.Geometries;
using Patika.Application.Abstractions;
using Patika.Application.Common;
using Patika.Domain.Entities;

namespace Patika.Application.Trails;

public interface ITrailService
{
    Task<TrailDetailsResponse> CreateAsync(CreateTrailRequest request, CancellationToken ct = default);
    Task<TrailDetailsResponse?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<TrailFeature?> GetPathAsync(Guid id, CancellationToken ct = default);

    /// <summary>Rotanın GPX dosyası (başka uygulamalarda açmak için). Görme izni yoksa null.</summary>
    Task<GpxFile?> GetGpxAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<TrailSummaryResponse>> ListPublicAsync(TrailListQuery query, CancellationToken ct = default);
    Task<PagedResult<TrailSummaryResponse>> ListMineAsync(TrailListQuery query, CancellationToken ct = default);
    Task<PagedResult<TrailSummaryResponse>> SearchNearbyAsync(TrailNearbyQuery query, CancellationToken ct = default);

    /// <summary>"Bu ay 42 km yürüdün": giriş yapan kullanıcının istatistikleri, kendi saat dilimine göre.</summary>
    Task<TrailStatsResponse> GetMyStatsAsync(TimeZoneInfo timeZone, CancellationToken ct = default);

    /// <summary>Kendi rotasını siler. Rota yoksa ya da başkasınınsa false.</summary>
    Task<bool> DeleteMineAsync(Guid id, CancellationToken ct = default);
}

public sealed class TrailService(ITrailRepository trails, ICurrentUser currentUser, TimeProvider clock) : ITrailService
{
    private static readonly GeometryFactory Geo = Geography.Factory;

    public async Task<TrailDetailsResponse> CreateAsync(CreateTrailRequest request, CancellationToken ct = default)
    {
        var points = request.Points;
        var metrics = TrailMetricsCalculator.Calculate(points);

        var elevations = FillMissingElevations(points);
        var coordinates = points
            .Select((p, i) => new CoordinateZ(p.Longitude, p.Latitude, elevations?[i] ?? 0))
            .ToArray<Coordinate>();

        var trail = new Trail
        {
            Id = Guid.NewGuid(),
            UserId = currentUser.RequireUserId(),
            Title = request.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            // Kullanıcı zorluk seçmediyse sunucunun önerisini kullan.
            Difficulty = request.Difficulty ?? metrics.SuggestedDifficulty,
            DistanceMeters = metrics.DistanceMeters,
            ElevationGainMeters = metrics.ElevationGainMeters,
            DurationSeconds = metrics.DurationSeconds,
            EstimatedMinutes = metrics.EstimatedMinutes,
            Path = Geo.CreateLineString(coordinates),
            HasElevation = elevations is not null,
            StartPoint = Geography.Point(points[0].Latitude, points[0].Longitude),
            IsPublic = request.IsPublic,
            CreatedAt = DateTime.UtcNow
        };

        await trails.AddAsync(trail, ct);

        var saved = await trails.GetByIdAsync(trail.Id, ct);
        return ToResponse(saved ?? trail);
    }

    public async Task<TrailDetailsResponse?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await GetVisibleAsync(id, ct) is { } trail ? ToResponse(trail) : null;

    public async Task<TrailFeature?> GetPathAsync(Guid id, CancellationToken ct = default) =>
        await GetVisibleAsync(id, ct) is { } trail ? TrailGeoJsonMapper.ToFeature(trail) : null;

    public async Task<GpxFile?> GetGpxAsync(Guid id, CancellationToken ct = default) =>
        await GetVisibleAsync(id, ct) is { } trail ? TrailGpxWriter.Write(trail) : null;

    public Task<PagedResult<TrailSummaryResponse>> ListPublicAsync(TrailListQuery query, CancellationToken ct = default) =>
        trails.ListPublicAsync(query.Normalize(), ct);

    public Task<PagedResult<TrailSummaryResponse>> ListMineAsync(TrailListQuery query, CancellationToken ct = default) =>
        trails.ListByOwnerAsync(currentUser.RequireUserId(), query.Normalize(), ct);

    public Task<PagedResult<TrailSummaryResponse>> SearchNearbyAsync(TrailNearbyQuery query, CancellationToken ct = default) =>
        trails.SearchNearbyAsync(query.Normalize(), ct);

    public async Task<TrailStatsResponse> GetMyStatsAsync(TimeZoneInfo timeZone, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var since = TrailStatsCalculator.WindowStartUtc(now, timeZone);
        var data = await trails.GetOwnerStatsAsync(currentUser.RequireUserId(), since, ct);
        return TrailStatsCalculator.Build(data, now, timeZone);
    }

    public Task<bool> DeleteMineAsync(Guid id, CancellationToken ct = default) =>
        trails.DeleteOwnedAsync(id, currentUser.RequireUserId(), ct);

    /// <summary>
    /// GPS bazen bir noktanın irtifasını vermez. O noktaya en yakın bilinen irtifayı
    /// (önce geriye, yoksa ileriye bakarak) koyarız. Hiçbir noktada irtifa yoksa null döner.
    /// </summary>
    public static double[]? FillMissingElevations(IReadOnlyList<TrackPointDto> points)
    {
        var firstKnown = points.FirstOrDefault(p => p.Elevation.HasValue)?.Elevation;
        if (firstKnown is null) return null;

        var result = new double[points.Count];
        var last = firstKnown.Value; // baştaki boşlukları ilk bilinen değerle doldur
        for (var i = 0; i < points.Count; i++)
        {
            last = points[i].Elevation ?? last;
            result[i] = last;
        }
        return result;
    }

    private async Task<Trail?> GetVisibleAsync(Guid id, CancellationToken ct)
    {
        var trail = await trails.GetByIdAsync(id, ct);

        // Gizli rotayı sadece sahibi görebilir. Başkasına "yok" diyoruz ki varlığı bile anlaşılmasın.
        if (trail is null || (!trail.IsPublic && trail.UserId != currentUser.UserId))
            return null;

        return trail;
    }

    private static TrailDetailsResponse ToResponse(Trail t) => new(
        t.Id,
        t.Title,
        t.Description,
        t.Difficulty,
        t.DistanceMeters,
        t.ElevationGainMeters,
        t.HasElevation,
        t.DurationSeconds,
        t.EstimatedMinutes,
        StartLatitude: t.StartPoint.Y,
        StartLongitude: t.StartPoint.X,
        PointCount: t.Path.NumPoints,
        t.IsPublic,
        OwnerUserName: t.User?.UserName,
        t.CreatedAt);
}
