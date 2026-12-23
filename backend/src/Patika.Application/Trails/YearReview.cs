namespace Patika.Application.Trails;

/// <summary>GET /api/trails/mine/year cevabı: "2026'da 340 km yürüdün" özeti.</summary>
public sealed record YearReviewResponse(
    int Year,
    PeriodStats Totals,
    PeriodStats PreviousYear, // karşılaştırma için: "geçen yıldan 40 km fazla"
    IReadOnlyList<MonthStats> Months, // 12 ay, Ocak'tan Aralık'a
    int ActiveDays, // yürüdüğün farklı gün sayısı
    int LongestStreakDays, // art arda yürüdüğün en uzun gün dizisi
    int? BusiestMonth, // en çok km yürüdüğün ay (1-12), yürüyüş yoksa null
    int? FavoriteWeekday, // en çok yürüdüğün gün: 0 Pazar … 6 Cumartesi
    TrailSummaryResponse? Longest,
    TrailSummaryResponse? HighestClimb,
    string TimeZone);

/// <summary>Repository'nin yıllık özet için döndürdüğü ham veri. Rows: geçen yılın başından bu yılın sonuna.</summary>
public sealed record OwnerYearData(
    IReadOnlyList<TrailStatRow> Rows,
    TrailSummaryResponse? Longest,
    TrailSummaryResponse? HighestClimb);

/// <summary>
/// Yıllık özet hesabı. Gün ve yıl sınırları kullanıcının saatine göre: İstanbul'da 1 Ocak 00:30'da
/// yapılan yürüyüş yeni yıla sayılır.
/// </summary>
public static class YearReviewCalculator
{
    /// <summary>Bundan önceki yıllar sorulamaz (uygulama yokken yürüyüş de yoktu).</summary>
    public const int FirstYear = 2000;

    /// <summary>Kullanıcının saatine göre şu anki yıl.</summary>
    public static int CurrentYear(DateTime nowUtc, TimeZoneInfo tz) => Local(nowUtc, tz).Year;

    /// <summary>Yılın başı ve sonu (UTC): [start, end).</summary>
    public static (DateTime StartUtc, DateTime EndUtc) YearRange(int year, TimeZoneInfo tz) =>
        (ToUtc(new DateTime(year, 1, 1), tz), ToUtc(new DateTime(year + 1, 1, 1), tz));

    public static YearReviewResponse Build(int year, OwnerYearData data, TimeZoneInfo tz)
    {
        var withDate = data.Rows.Select(r => (Row: r, Date: DateOnly.FromDateTime(Local(r.CreatedAt, tz)))).ToList();
        var thisYear = withDate.Where(x => x.Date.Year == year).ToList();
        var previous = withDate.Where(x => x.Date.Year == year - 1).Select(x => x.Row);

        var months = Enumerable.Range(1, 12)
            .Select(m =>
            {
                var rows = thisYear.Where(x => x.Date.Month == m).Select(x => x.Row).ToList();
                return new MonthStats(year, m, rows.Count, rows.Sum(r => r.DistanceMeters));
            })
            .ToList();

        var days = thisYear.Select(x => x.Date).Distinct().Order().ToList();

        int? busiestMonth = thisYear.Count == 0
            ? null
            : months.OrderByDescending(m => m.DistanceMeters).ThenByDescending(m => m.TrailCount).ThenBy(m => m.Month).First().Month;

        int? favoriteWeekday = thisYear.Count == 0
            ? null
            : (int)thisYear
                .GroupBy(x => x.Date.DayOfWeek)
                .OrderByDescending(g => g.Count())
                .ThenByDescending(g => g.Sum(x => x.Row.DistanceMeters))
                .ThenBy(g => g.Key)
                .First().Key;

        return new YearReviewResponse(
            year,
            Sum(thisYear.Select(x => x.Row)),
            Sum(previous),
            months,
            days.Count,
            LongestStreak(days),
            busiestMonth,
            favoriteWeekday,
            data.Longest,
            data.HighestClimb,
            tz.Id);
    }

    /// <summary>Sıralı, tekrarsız günlerde art arda gelen en uzun dizi.</summary>
    public static int LongestStreak(IReadOnlyList<DateOnly> sortedDays)
    {
        int best = 0, current = 0;
        for (var i = 0; i < sortedDays.Count; i++)
        {
            current = i > 0 && sortedDays[i].DayNumber - sortedDays[i - 1].DayNumber == 1 ? current + 1 : 1;
            best = Math.Max(best, current);
        }
        return best;
    }

    private static PeriodStats Sum(IEnumerable<TrailStatRow> rows)
    {
        var list = rows.ToList();
        return new PeriodStats(
            list.Count,
            list.Sum(r => r.DistanceMeters),
            list.Sum(r => r.ElevationGainMeters),
            list.Sum(r => (long)(r.DurationSeconds ?? 0)));
    }

    private static DateTime Local(DateTime utc, TimeZoneInfo tz) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), tz);

    private static DateTime ToUtc(DateTime local, TimeZoneInfo tz)
    {
        // Yaz saati gece yarısı başlayan ülkelerde 00:00 hiç yaşanmaz: o zaman bir saat sonrası.
        while (tz.IsInvalidTime(local)) local = local.AddHours(1);
        return TimeZoneInfo.ConvertTimeToUtc(local, tz);
    }
}
