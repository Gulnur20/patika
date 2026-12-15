using Patika.Application.Trails;
using Patika.Domain.Enums;

namespace Patika.Application.Tests;

public class TrailMetricsCalculatorTests
{
    [Fact]
    public void Haversine_OneDegreeOfLatitude_IsAbout111Km()
    {
        var a = new TrackPointDto(37.0, 28.0);
        var b = new TrackPointDto(38.0, 28.0);

        var meters = TrailMetricsCalculator.HaversineMeters(a, b);

        Assert.InRange(meters, 111_000, 111_400);
    }

    [Fact]
    public void Haversine_SamePoint_IsZero()
    {
        var p = new TrackPointDto(37.2153, 28.3636);

        Assert.Equal(0, TrailMetricsCalculator.HaversineMeters(p, p), precision: 6);
    }

    [Fact]
    public void ElevationGain_SteadyClimb_CountsWholeClimb()
    {
        double[] elevations = [100, 110, 120, 130, 150];

        Assert.Equal(50, TrailMetricsCalculator.ElevationGain(elevations));
    }

    [Fact]
    public void ElevationGain_SmallGpsNoiseOnFlatGround_IsIgnored()
    {
        // Düz sahilde GPS irtifası 1-2 metre titriyor: bu yokuş değil.
        double[] elevations = [10, 11, 10, 12, 10, 11, 9, 11, 10];

        Assert.Equal(0, TrailMetricsCalculator.ElevationGain(elevations));
    }

    [Fact]
    public void ElevationGain_UpDownUp_CountsOnlyTheClimbs()
    {
        // 100'den 200'e çık (+100), 150'ye in, 250'ye çık (+100)
        double[] elevations = [100, 200, 150, 250];

        Assert.Equal(200, TrailMetricsCalculator.ElevationGain(elevations));
    }

    [Fact]
    public void EstimateMinutes_FlatFiveKm_IsOneHour()
    {
        Assert.Equal(60, TrailMetricsCalculator.EstimateMinutes(5_000, 0));
    }

    [Fact]
    public void EstimateMinutes_Adds10MinutesPer100MetersOfClimb()
    {
        Assert.Equal(90, TrailMetricsCalculator.EstimateMinutes(5_000, 300));
    }

    [Theory]
    [InlineData(4_000, 100, Difficulty.Easy)]
    [InlineData(8_000, 100, Difficulty.Moderate)]
    [InlineData(4_000, 400, Difficulty.Moderate)]
    [InlineData(15_000, 100, Difficulty.Hard)]
    [InlineData(5_000, 800, Difficulty.Hard)]
    public void SuggestDifficulty_UsesDistanceAndClimb(double meters, double gain, Difficulty expected)
    {
        Assert.Equal(expected, TrailMetricsCalculator.SuggestDifficulty(meters, gain));
    }

    [Fact]
    public void Calculate_WithTimestamps_ReturnsDurationBetweenFirstAndLastPoint()
    {
        var start = new DateTimeOffset(2026, 12, 13, 10, 0, 0, TimeSpan.FromHours(3));
        TrackPointDto[] points =
        [
            new(37.2153, 28.3636, 10, start),
            new(37.2157, 28.3641, 14, start.AddMinutes(1)),
            new(37.2162, 28.3649, 20, start.AddMinutes(2)),
        ];

        var metrics = TrailMetricsCalculator.Calculate(points);

        Assert.Equal(120, metrics.DurationSeconds);
        Assert.InRange(metrics.DistanceMeters, 140, 160);
        Assert.Equal(10, metrics.ElevationGainMeters);
    }

    [Fact]
    public void Calculate_WithoutTimestamps_HasNoDuration()
    {
        TrackPointDto[] points = [new(37.0, 28.0), new(37.01, 28.0)];

        Assert.Null(TrailMetricsCalculator.Calculate(points).DurationSeconds);
    }
}
