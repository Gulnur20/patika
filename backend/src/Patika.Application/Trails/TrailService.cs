using NetTopologySuite;
using NetTopologySuite.Geometries;
using Patika.Application.Abstractions;
using Patika.Domain.Entities;

namespace Patika.Application.Trails;

public interface ITrailService
{
    Task<TrailDetailsResponse> CreateAsync(CreateTrailRequest request, CancellationToken ct = default);
    Task<TrailDetailsResponse?> GetByIdAsync(Guid id, CancellationToken ct = default);
}

public sealed class TrailService(ITrailRepository trails, ICurrentUser currentUser) : ITrailService
{
    // SRID 4326 = GPS koordinat sistemi. X = boylam, Y = enlem, Z = irtifa.
    private static readonly GeometryFactory Geo = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);

    public async Task<TrailDetailsResponse> CreateAsync(CreateTrailRequest request, CancellationToken ct = default)
    {
        var points = request.Points;
        var metrics = TrailMetricsCalculator.Calculate(points);

        var coordinates = points
            .Select(p => new CoordinateZ(p.Longitude, p.Latitude, p.Elevation ?? 0))
            .ToArray<Coordinate>();

        var trail = new Trail
        {
            Id = Guid.NewGuid(),
            UserId = currentUser.UserId,
            Title = request.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            // Kullanıcı zorluk seçmediyse sunucunun önerisini kullan.
            Difficulty = request.Difficulty ?? metrics.SuggestedDifficulty,
            DistanceMeters = metrics.DistanceMeters,
            ElevationGainMeters = metrics.ElevationGainMeters,
            DurationSeconds = metrics.DurationSeconds,
            EstimatedMinutes = metrics.EstimatedMinutes,
            Path = Geo.CreateLineString(coordinates),
            StartPoint = Geo.CreatePoint(new Coordinate(points[0].Longitude, points[0].Latitude)),
            IsPublic = request.IsPublic,
            CreatedAt = DateTime.UtcNow
        };

        await trails.AddAsync(trail, ct);

        var saved = await trails.GetByIdAsync(trail.Id, ct);
        return ToResponse(saved ?? trail);
    }

    public async Task<TrailDetailsResponse?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var trail = await trails.GetByIdAsync(id, ct);

        // Gizli rotayı sadece sahibi görebilir. Başkasına "yok" diyoruz ki varlığı bile anlaşılmasın.
        if (trail is null || (!trail.IsPublic && trail.UserId != currentUser.UserId))
            return null;

        return ToResponse(trail);
    }

    private static TrailDetailsResponse ToResponse(Trail t) => new(
        t.Id,
        t.Title,
        t.Description,
        t.Difficulty,
        t.DistanceMeters,
        t.ElevationGainMeters,
        t.DurationSeconds,
        t.EstimatedMinutes,
        StartLatitude: t.StartPoint.Y,
        StartLongitude: t.StartPoint.X,
        PointCount: t.Path.NumPoints,
        t.IsPublic,
        OwnerUserName: t.User?.UserName,
        t.CreatedAt);
}
