using NetTopologySuite.Geometries;
using Patika.Application.Common;
using Patika.Application.Trails;

namespace Patika.Application.Tests;

public class TrailHeatmapBuilderTests
{
    private static LineString Line(params (double Lat, double Lon)[] points) =>
        Geography.Factory.CreateLineString(points.Select(p => new Coordinate(p.Lon, p.Lat)).ToArray());

    /// <summary>Kuzeye düz bir çizgi, metre metre: sadeleşince iki uç kalmalı.</summary>
    private static LineString Straight(double startLat, double lon, int points) =>
        Line(Enumerable.Range(0, points).Select(i => (startLat + i * 0.00001, lon)).ToArray());

    [Fact]
    public void NoWalks_IsEmpty()
    {
        var map = TrailHeatmapBuilder.Build([]);

        Assert.Equal(0, map.WalkCount);
        Assert.Empty(map.Lines);
        Assert.Null(map.Bounds);
    }

    [Fact]
    public void Lines_AreLatLonPairs_WithTotalsAndBounds()
    {
        var map = TrailHeatmapBuilder.Build(
        [
            new HeatmapWalk(Line((37.2153, 28.3636), (37.2253, 28.3700)), 1200),
            new HeatmapWalk(Line((36.5000, 29.1000), (36.5100, 29.0900)), 1500),
        ]);

        Assert.Equal(2, map.WalkCount);
        Assert.Equal(2700, map.TotalDistanceMeters);
        Assert.Equal([37.2153, 28.3636], map.Lines[0][0]); // [enlem, boylam]: GeoJSON'un tersi
        Assert.Equal([36.5, 28.3636, 37.2253, 29.1], map.Bounds!);
    }

    [Fact]
    public void StraightStretches_AreSimplified_ButCornersStay()
    {
        // Kuzeye 100 nokta, sonra doğuya 100 nokta: köşe kalmalı, aradakiler gitmeli.
        var north = Enumerable.Range(0, 100).Select(i => (37.0 + i * 0.00001, 28.0));
        var east = Enumerable.Range(1, 100).Select(i => (37.00099, 28.0 + i * 0.00001));
        var map = TrailHeatmapBuilder.Build([new HeatmapWalk(Line([.. north, .. east]), 200)]);

        Assert.Equal([[37.0, 28.0], [37.00099, 28.0], [37.00099, 28.001]], map.Lines[0]);
    }

    [Fact]
    public void ManyPoints_StayUnderTheLimit()
    {
        // 40 kıvrımlı yürüyüş × 1000 nokta = 40.000 nokta: sınırın çok üstünde.
        var walks = Enumerable.Range(0, 40).Select(w => new HeatmapWalk(
            Line(Enumerable.Range(0, 1000)
                .Select(i => (37.0 + w * 0.01 + i * 0.0001, 28.0 + Math.Sin(i / 3.0) * 0.0003))
                .ToArray()),
            10_000)).ToList();

        var map = TrailHeatmapBuilder.Build(walks);

        Assert.InRange(map.Lines.Sum(l => l.Length), 2 * walks.Count, TrailHeatmapBuilder.MaxPoints);
        Assert.Equal(40, map.Lines.Count);
    }

    [Fact]
    public void Coordinates_AreRoundedToAboutAMetre()
    {
        var map = TrailHeatmapBuilder.Build([new HeatmapWalk(Line((37.123456789, 28.987654321), (37.2, 28.9)), 100)]);

        Assert.Equal([37.12346, 28.98765], map.Lines[0][0]);
    }

    [Fact]
    public void StraightLine_KeepsOnlyItsEnds()
    {
        var map = TrailHeatmapBuilder.Build([new HeatmapWalk(Straight(37.0, 28.0, 500), 550)]);

        Assert.Equal(2, map.Lines[0].Length);
    }
}
