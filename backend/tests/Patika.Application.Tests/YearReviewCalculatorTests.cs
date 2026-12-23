using Patika.Application.Trails;

namespace Patika.Application.Tests;

public class YearReviewCalculatorTests
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul"); // UTC+3

    private static DateTime Utc(string s) => DateTime.SpecifyKind(DateTime.Parse(s), DateTimeKind.Utc);

    private static TrailStatRow Row(string createdUtc, double km, double gain = 0, int? seconds = null) =>
        new(Utc(createdUtc), km * 1000, gain, seconds);

    private static YearReviewResponse Build(params TrailStatRow[] rows) =>
        YearReviewCalculator.Build(2026, new OwnerYearData(rows, null, null), Istanbul);

    [Fact]
    public void YearRange_FollowsUserTimeZone()
    {
        var (start, end) = YearReviewCalculator.YearRange(2026, Istanbul);
        Assert.Equal(Utc("2025-12-31T21:00:00"), start);
        Assert.Equal(Utc("2026-12-31T21:00:00"), end);
        Assert.Equal(2027, YearReviewCalculator.CurrentYear(Utc("2026-12-31T21:30:00"), Istanbul));
    }

    [Fact]
    public void Totals_SplitThisYearAndPreviousYear_ByLocalDate()
    {
        var review = Build(
            Row("2025-12-31T21:30:00", 5, gain: 100, seconds: 3600), // İstanbul'da 1 Ocak 2026 00:30 → bu yıl
            Row("2025-12-31T20:30:00", 3),                            // 31 Aralık 2025 23:30 → geçen yıl
            Row("2026-06-10T08:00:00", 2, gain: 50));

        Assert.Equal(new PeriodStats(2, 7000, 150, 3600), review.Totals);
        Assert.Equal(new PeriodStats(1, 3000, 0, 0), review.PreviousYear);
        Assert.Equal(12, review.Months.Count);
        Assert.Equal(5000, review.Months[0].DistanceMeters);
        Assert.Equal(2000, review.Months[5].DistanceMeters);
        Assert.Equal(1, review.BusiestMonth);
    }

    [Fact]
    public void ActiveDays_And_LongestStreak_CountDistinctLocalDays()
    {
        var review = Build(
            Row("2026-03-01T08:00:00", 1),
            Row("2026-03-01T15:00:00", 1), // aynı gün ikinci yürüyüş
            Row("2026-03-02T08:00:00", 1),
            Row("2026-03-03T08:00:00", 1),
            Row("2026-03-10T08:00:00", 1),
            Row("2026-03-11T08:00:00", 1));

        Assert.Equal(5, review.ActiveDays);
        Assert.Equal(3, review.LongestStreakDays);
    }

    [Fact]
    public void FavoriteWeekday_IsMostWalkedDay()
    {
        var review = Build(
            Row("2026-12-19T08:00:00", 1), // Cumartesi
            Row("2026-12-12T08:00:00", 1), // Cumartesi
            Row("2026-12-16T08:00:00", 9)); // Çarşamba: tek ama uzun

        Assert.Equal((int)DayOfWeek.Saturday, review.FavoriteWeekday);
    }

    [Fact]
    public void NoWalks_GivesZerosAndNulls()
    {
        var review = Build();

        Assert.Equal(PeriodStats.Empty, review.Totals);
        Assert.Equal(0, review.ActiveDays);
        Assert.Equal(0, review.LongestStreakDays);
        Assert.Null(review.BusiestMonth);
        Assert.Null(review.FavoriteWeekday);
        Assert.All(review.Months, m => Assert.Equal(0, m.TrailCount));
    }
}
