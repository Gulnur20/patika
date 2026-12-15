using System.Text.Json;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using Patika.Application.Trails;
using Patika.Domain.Entities;
using Patika.Domain.Enums;

namespace Patika.Application.Tests;

public class TrailGeoJsonMapperTests
{
    private static readonly GeometryFactory Geo = NtsGeometryServices.Instance.CreateGeometryFactory(4326);

    private static Trail SampleTrail() => new()
    {
        Id = Guid.NewGuid(),
        Title = "Gökova sahil",
        Difficulty = Difficulty.Easy,
        DistanceMeters = 153,
        EstimatedMinutes = 3,
        // X = boylam, Y = enlem, Z = irtifa
        Path = Geo.CreateLineString(new Coordinate[]
        {
            new CoordinateZ(28.3636, 37.2153, 10),
            new CoordinateZ(28.3649, 37.2162, 20),
            new CoordinateZ(28.3641, 37.2157, 14),
        }),
        StartPoint = Geo.CreatePoint(new Coordinate(28.3636, 37.2153)),
        HasElevation = true
    };

    [Fact]
    public void WithoutElevation_CoordinatesHaveOnlyLongitudeLatitude()
    {
        var trail = SampleTrail();
        trail.HasElevation = false;

        var feature = TrailGeoJsonMapper.ToFeature(trail);

        Assert.Equal([28.3636, 37.2153], feature.Geometry.Coordinates[0]);
    }

    [Fact]
    public void Coordinates_AreLongitudeLatitudeElevation_InGeoJsonOrder()
    {
        var feature = TrailGeoJsonMapper.ToFeature(SampleTrail());

        Assert.Equal([28.3636, 37.2153, 10], feature.Geometry.Coordinates[0]);
        Assert.Equal(3, feature.Geometry.Coordinates.Count);
    }

    [Fact]
    public void Bbox_IsWestSouthEastNorth()
    {
        var feature = TrailGeoJsonMapper.ToFeature(SampleTrail());

        Assert.Equal([28.3636, 37.2153, 28.3649, 37.2162], feature.Bbox);
    }

    [Fact]
    public void Serialized_HasGeoJsonTypeFieldsFirst()
    {
        var json = JsonSerializer.Serialize(
            TrailGeoJsonMapper.ToFeature(SampleTrail()),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.StartsWith("{\"type\":\"Feature\"", json);
        Assert.Contains("\"geometry\":{\"type\":\"LineString\",\"coordinates\":[[28.3636,37.2153,10]", json);
    }
}
