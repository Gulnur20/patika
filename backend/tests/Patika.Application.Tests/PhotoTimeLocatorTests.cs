using NetTopologySuite.Geometries;
using Patika.Application.Common;
using Patika.Application.Photos;
using Patika.Application.Trails;

namespace Patika.Application.Tests;

public class PhotoTimeLocatorTests
{
    private static readonly DateTime T0 = new(2026, 12, 18, 8, 0, 0, DateTimeKind.Utc);

    // Kuzeye yürüyüş: 08:00 → 08:10 → 08:20, her 10 dakikada 0,01° (~1,1 km).
    private static readonly LineString Path = Line((37.20, 28.36), (37.21, 28.36), (37.22, 28.36));
    private static readonly DateTime[] Times = [T0, T0.AddMinutes(10), T0.AddMinutes(20)];

    private static LineString Line(params (double Lat, double Lon)[] points) =>
        Geography.Factory.CreateLineString(points.Select(p => new CoordinateZ(p.Lon, p.Lat, 0)).ToArray<Coordinate>());

    [Fact]
    public void BetweenTwoPoints_IsInterpolated()
    {
        var p = PhotoTimeLocator.Locate(Path, Times, T0.AddMinutes(15))!;

        Assert.Equal(37.215, p.Y, 6);
        Assert.Equal(28.36, p.X, 6);
    }

    [Fact]
    public void ExactlyAtAPoint_IsThatPoint()
    {
        var p = PhotoTimeLocator.Locate(Path, Times, T0.AddMinutes(10))!;

        Assert.Equal(37.21, p.Y, 6);
    }

    [Theory]
    [InlineData(-5, 37.20)] // başlamadan 5 dk önce, başlangıç noktasında
    [InlineData(25, 37.22)] // bitirdikten 5 dk sonra, bitiş noktasında
    public void ShortlyBeforeOrAfter_SnapsToTheEnds(int minutes, double expectedLatitude)
    {
        var p = PhotoTimeLocator.Locate(Path, Times, T0.AddMinutes(minutes))!;

        Assert.Equal(expectedLatitude, p.Y, 6);
    }

    [Theory]
    [InlineData(-11)]
    [InlineData(31)]
    [InlineData(60 * 24)] // ertesi gün
    public void OutsideTheWalk_IsUnknown(int minutes)
    {
        Assert.Null(PhotoTimeLocator.Locate(Path, Times, T0.AddMinutes(minutes)));
    }

    [Fact]
    public void LongBreakAtTheSamePlace_IsStillLocated()
    {
        // 40 dakikalık mola: iki nokta 10 m arayla, aradaki her an o civarda.
        var path = Line((37.20, 28.36), (37.20009, 28.36));
        var p = PhotoTimeLocator.Locate(path, [T0, T0.AddMinutes(40)], T0.AddMinutes(20));

        Assert.NotNull(p);
    }

    [Fact]
    public void GpsGap_OnlyNearTheKnownPoints()
    {
        // 30 dakika sinyal yok, bu sırada 3 km gidilmiş: aradaki yol bilinmiyor.
        var path = Line((37.20, 28.36), (37.23, 28.36));
        DateTime[] times = [T0, T0.AddMinutes(30)];

        Assert.Equal(37.20, PhotoTimeLocator.Locate(path, times, T0.AddMinutes(5))!.Y, 6);
        Assert.Equal(37.23, PhotoTimeLocator.Locate(path, times, T0.AddMinutes(25))!.Y, 6);
        Assert.Null(PhotoTimeLocator.Locate(path, times, T0.AddMinutes(15)));
    }

    [Fact]
    public void WithoutTimes_IsUnknown()
    {
        Assert.Null(PhotoTimeLocator.Locate(Path, null, T0));
        Assert.Null(PhotoTimeLocator.Locate(Path, [T0, T0.AddMinutes(10)], T0)); // sayı tutmuyor
    }

    [Fact]
    public void PointTimesOf_RequiresEveryPointToHaveATime_InOrder()
    {
        var t = new DateTimeOffset(T0);
        TrackPointDto At(int minutes) => new(37, 28, null, t.AddMinutes(minutes));

        Assert.Equal([T0, T0.AddMinutes(1)], TrailService.PointTimesOf([At(0), At(1)])!);
        Assert.Null(TrailService.PointTimesOf([At(0), new TrackPointDto(37, 28)])); // biri saatsiz
        Assert.Null(TrailService.PointTimesOf([At(1), At(0)])); // zaman geri gidiyor
    }
}
