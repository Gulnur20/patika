using Patika.Application.Trails;

namespace Patika.Application.Tests;

public class TrailStatsCalculatorTests
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul"); // UTC+3
    private static readonly DateTime Now = Utc("2026-12-16T10:00:00");

    private static DateTime Utc(string s) => DateTime.SpecifyKind(DateTime.Parse(s), DateTimeKind.Utc);

    private static TrailStatRow Row(string createdUtc, double km, double gain = 0, int? seconds = null) =>
        new(Utc(createdUtc), km * 1000, gain, seconds);

    private static TrailStatsResponse Build(params TrailStatRow[] rows) =>
        TrailStatsCalculator.Build(new OwnerStatsData(PeriodStats.Empty, rows, null), Now, Istanbul);

    [Fact]
    public void WindowStart_IsFirstDayOfFifthPreviousMonth_InLocalTime()
    {
        // Aralık dahil 6 ay: Temmuz-Aralık. 1 Temmuz 00:00 İstanbul = 30 Haziran 21:00 UTC.
        Assert.Equal(Utc("2026-06-30T21:00:00"), TrailStatsCalculator.WindowStartUtc(Now, Istanbul));
    }

    [Fact]
    public void LastMonths_HasSixMonths_OldestFirst_EmptyMonthsAreZero()
    {
        var stats = Build(Row("2026-10-05T08:00:00", 4));

        Assert.Equal(
            [(2026, 7), (2026, 8), (2026, 9), (2026, 10), (2026, 11), (2026, 12)],
            stats.LastMonths.Select(m => (m.Year, m.Month)));
        Assert.Equal(4000, stats.LastMonths.Single(m => m.Month == 10).DistanceMeters);
        Assert.All(stats.LastMonths.Where(m => m.Month != 10), m => Assert.Equal(0, m.TrailCount));
    }

    [Fact]
    public void MonthBoundary_FollowsUserTimeZone_NotUtc()
    {
        var stats = Build(
            Row("2026-11-30T21:30:00", 5),  // İstanbul'da 1 Aralık 00:30 → Aralık
            Row("2026-11-30T20:30:00", 3)); // İstanbul'da 30 Kasım 23:30 → Kasım

        Assert.Equal(1, stats.ThisMonth.TrailCount);
        Assert.Equal(5000, stats.ThisMonth.DistanceMeters);
        Assert.Equal(3000, stats.LastMonths.Single(m => m.Month == 11).DistanceMeters);
    }

    [Fact]
    public void ThisMonth_SumsDistanceElevationAndDuration_MissingDurationCountsAsZero()
    {
        var stats = Build(
            Row("2026-12-02T08:00:00", 2.5, gain: 120, seconds: 3600),
            Row("2026-12-10T08:00:00", 4, gain: 80, seconds: null));

        Assert.Equal(new PeriodStats(2, 6500, 200, 3600), stats.ThisMonth);
    }

    [Fact]
    public void NoTrails_GivesZeros()
    {
        var stats = Build();

        Assert.Equal(PeriodStats.Empty, stats.ThisMonth);
        Assert.Equal(6, stats.LastMonths.Count);
        Assert.Null(stats.Longest);
    }

    [Theory]
    [InlineData(null, "UTC")]
    [InlineData("", "UTC")]
    [InlineData("Europe/Istanbul", "Europe/Istanbul")]
    public void TryResolveTimeZone_AcceptsIanaNamesAndDefaultsToUtc(string? input, string expectedId)
    {
        Assert.True(TrailStatsCalculator.TryResolveTimeZone(input, out var tz));
        Assert.Equal(expectedId, tz.Id);
    }

    [Fact]
    public void TryResolveTimeZone_RejectsUnknownNames()
    {
        Assert.False(TrailStatsCalculator.TryResolveTimeZone("Mars/Olympus", out _));
    }
}
