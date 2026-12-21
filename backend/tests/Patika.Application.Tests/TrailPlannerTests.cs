using Patika.Application.Trails;

namespace Patika.Application.Tests;

public class TrailPlannerTests
{
    private static PlanTrailRequest Request(params PlanPoint[] points) => new("Plan", null, null, false, points);

    [Fact]
    public void Densify_KeepsTappedPoints_AndFillsGapsEvenly()
    {
        // ~111 m kuzeye, sonra 0 m (aynı nokta), sonra ~55 m kuzeye.
        PlanPoint a = new(37.0, 28.0), b = new(37.001, 28.0), c = new(37.0015, 28.0);

        var points = TrailPlanner.Densify([a, b, b, c], spacingMeters: 30);

        Assert.Equal(a, points[0]);
        Assert.Equal(c, points[^1]);
        Assert.Contains(b, points);
        // a + 3 ara + b (111 m → 4 parça), tekrarlanan b, 1 ara + c (55 m → 2 parça)
        Assert.Equal(1 + 3 + 1 + 1 + 1 + 1, points.Count);
        Assert.Equal(37.00025, points[1].Latitude, 6);
    }

    [Theory]
    [InlineData(1_000, 30)]     // kısa rota: SRTM çözünürlüğü
    [InlineData(29_900, 100)]   // uzun rota: en fazla 300 nokta
    public void Spacing_GrowsWithLength(double length, double expected)
    {
        Assert.Equal(expected, TrailPlanner.SpacingFor(length), 0);
    }

    [Fact]
    public void LongRoute_IsSampledWithAtMostMaxSamplesPlusTappedPoints()
    {
        var points = Enumerable.Range(0, 50).Select(i => new PlanPoint(37.0 + i * 0.005, 28.0)).ToList(); // ~27 km
        var length = TrailPlanner.LengthMeters(points);

        var dense = TrailPlanner.Densify(points, TrailPlanner.SpacingFor(length));

        Assert.InRange(dense.Count, 250, TrailPlanner.MaxSamples + points.Count);
    }

    [Fact]
    public void Validate_NeedsTwoPoints_ReasonableLength_AndATitle()
    {
        Assert.Contains("points", TrailPlanner.Validate(Request(new PlanPoint(37, 28))).Keys);
        Assert.Contains("points", TrailPlanner.Validate(Request(new PlanPoint(37, 28), new PlanPoint(37, 28))).Keys); // 0 m
        Assert.Contains("points", TrailPlanner.Validate(Request(new PlanPoint(37, 28), new PlanPoint(38, 28))).Keys); // 111 km
        Assert.Contains("points", TrailPlanner.Validate(Request(new PlanPoint(91, 28), new PlanPoint(37, 28))).Keys);
        Assert.Contains("title", TrailPlanner.Validate(new PlanTrailRequest("", null, null, false,
            [new PlanPoint(37, 28), new PlanPoint(37.01, 28)])).Keys);
        Assert.Empty(TrailPlanner.Validate(Request(new PlanPoint(37, 28), new PlanPoint(37.01, 28))));
    }

    [Fact]
    public void Validate_HandlesMissingPoints()
    {
        Assert.Contains("points", TrailPlanner.Validate(new PlanTrailRequest("Plan", null, null, false, null!)).Keys);
    }
}
