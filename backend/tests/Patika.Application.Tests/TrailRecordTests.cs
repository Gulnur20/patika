using NetTopologySuite.Geometries;
using Patika.Application.Common;
using Patika.Application.Trails;

namespace Patika.Application.Tests;

public class TrailRecordTests
{
    /// <summary>(enlem, boylam) çiftlerinden çizgi.</summary>
    private static LineString Line(params (double Lat, double Lon)[] points) =>
        Geography.Factory.CreateLineString(points.Select(p => new Coordinate(p.Lon, p.Lat)).ToArray());

    /// <summary>Kuzeye ~2,2 km, sonra doğuya ~0,9 km; her ~110 m'de bir nokta. offset: çizgiyi doğuya kaydırır (derece).</summary>
    private static LineString LShape(double offset = 0, int skip = 0)
    {
        var north = Enumerable.Range(0, 21).Select(i => (37.20 + i * 0.001, 28.36 + offset));
        var east = Enumerable.Range(1, 8).Select(i => (37.22, 28.36 + offset + i * 0.00125));
        return Line([.. north.Concat(east).Where((_, i) => skip == 0 || i % skip == 0 || i == 28)]);
    }

    private const double LLength = 3110;

    [Fact]
    public void SameWalk_WithGpsNoiseAndFewerPoints_IsTheSameRoute()
    {
        // ~45 m doğuya kaymış (GPS ya da patikanın öbür kenarı) ve noktaların yarısı (köşe dahil).
        Assert.True(RouteMatcher.IsSameRoute(LShape(), LLength, LShape(offset: 0.0005, skip: 2), LLength * 1.02));
    }

    [Fact]
    public void ParallelPathFarAway_IsNotTheSameRoute()
    {
        // ~180 m doğudaki paralel yol: başı-sonu da uzak.
        Assert.False(RouteMatcher.IsSameRoute(LShape(), LLength, LShape(offset: 0.002), LLength));
    }

    [Fact]
    public void SameStartAndEnd_ButDifferentWayBetween_IsNotTheSameRoute()
    {
        // Önce doğuya sonra kuzeye: başı ve sonu aynı, uzunluk aynı, ama başka yol.
        var other = Line([
            .. Enumerable.Range(0, 9).Select(i => (37.20, 28.36 + i * 0.00125)),
            .. Enumerable.Range(1, 20).Select(i => (37.20 + i * 0.001, 28.37)),
        ]);

        Assert.False(RouteMatcher.IsSameRoute(LShape(), LLength, other, LLength));
    }

    [Fact]
    public void MuchShorterWalk_FromTheSameStart_IsNotTheSameRoute()
    {
        var half = Line([.. Enumerable.Range(0, 11).Select(i => (37.20 + i * 0.001, 28.36))]);

        Assert.False(RouteMatcher.IsSameRoute(LShape(), LLength, half, 1110));
    }

    private static readonly DateTime Day = new(2026, 7, 1, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void FirstTime_HasNoPreviousOrBest()
    {
        var record = TrailRecordBuilder.Build(new RecordWalk(Guid.NewGuid(), Day, 3600), []);

        Assert.Equal((1, 1), (record.Attempts, record.Rank));
        Assert.Null(record.Previous);
        Assert.Null(record.Best);
        Assert.False(record.IsBest);
    }

    [Fact]
    public void FasterThanAllOthers_IsANewBest_ComparedToTheMostRecentPrevious()
    {
        var oldBest = new RecordWalk(Guid.NewGuid(), Day.AddDays(-30), 3500);
        var lastTime = new RecordWalk(Guid.NewGuid(), Day.AddDays(-7), 3700);
        var now = new RecordWalk(Guid.NewGuid(), Day, 3400);

        var record = TrailRecordBuilder.Build(now, [oldBest, lastTime]);

        Assert.Equal((3, 1), (record.Attempts, record.Rank));
        Assert.True(record.IsBest);
        Assert.Equal(lastTime, record.Previous);
        Assert.Equal(oldBest, record.Best);
    }

    [Fact]
    public void OlderWalk_ComparesOnlyWithWalksBeforeIt()
    {
        var first = new RecordWalk(Guid.NewGuid(), Day.AddDays(-30), 3500);
        var later = new RecordWalk(Guid.NewGuid(), Day.AddDays(7), 3000);
        var now = new RecordWalk(Guid.NewGuid(), Day, 3600);

        var record = TrailRecordBuilder.Build(now, [first, later]);

        Assert.Equal(first, record.Previous); // sonraki yürüyüş "geçen sefer" değil
        Assert.Equal(later, record.Best);
        Assert.Equal(3, record.Rank);
    }

    [Fact]
    public void EqualTime_IsNotANewRecord()
    {
        var before = new RecordWalk(Guid.NewGuid(), Day.AddDays(-1), 3600);

        Assert.False(TrailRecordBuilder.Build(new RecordWalk(Guid.NewGuid(), Day, 3600), [before]).IsBest);
    }
}
