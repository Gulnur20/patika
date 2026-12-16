namespace Patika.Application.Trails;

/// <summary>Bir zaman aralığındaki toplamlar: "3 yürüyüş, 12,4 km, 340 m yokuş, 4 saat".</summary>
public sealed record PeriodStats(int TrailCount, double DistanceMeters, double ElevationGainMeters, long DurationSeconds)
{
    public static readonly PeriodStats Empty = new(0, 0, 0, 0);
}

/// <summary>Grafikteki bir ay. Month: 1-12, kullanıcının kendi saat dilimine göre.</summary>
public sealed record MonthStats(int Year, int Month, int TrailCount, double DistanceMeters);

/// <summary>GET /api/trails/mine/stats cevabı.</summary>
public sealed record TrailStatsResponse(
    PeriodStats AllTime,
    PeriodStats ThisMonth,
    IReadOnlyList<MonthStats> LastMonths, // eskiden yeniye, yürüyüş olmayan aylar 0 ile
    TrailSummaryResponse? Longest,
    string TimeZone);

/// <summary>Veritabanından istatistik için okunan hafif satır (çizgi/path yok).</summary>
public sealed record TrailStatRow(DateTime CreatedAt, double DistanceMeters, double ElevationGainMeters, int? DurationSeconds);

/// <summary>Repository'nin istatistik için döndürdüğü ham veri.</summary>
public sealed record OwnerStatsData(PeriodStats AllTime, IReadOnlyList<TrailStatRow> Recent, TrailSummaryResponse? Longest);

/// <summary>
/// "Bu ay" ve aylık grafik. Ay sınırı kullanıcının saatine göre çizilir: İstanbul'da 1 Aralık 00:30'da
/// yapılan yürüyüş UTC'de hâlâ 30 Kasım'dır ama kullanıcı için Aralık'tır.
/// </summary>
public static class TrailStatsCalculator
{
    /// <summary>Grafikte kaç ay gösterilir (bu ay dahil).</summary>
    public const int MonthCount = 6;

    /// <summary>Grafiğin ilk ayının başlangıcı (UTC). Veritabanından sadece bundan sonrası okunur.</summary>
    public static DateTime WindowStartUtc(DateTime nowUtc, TimeZoneInfo tz) =>
        ToUtc(FirstMonth(nowUtc, tz), tz);

    public static TrailStatsResponse Build(OwnerStatsData data, DateTime nowUtc, TimeZoneInfo tz)
    {
        var byMonth = data.Recent
            .GroupBy(r => MonthOf(r.CreatedAt, tz))
            .ToDictionary(g => g.Key, g => g.ToList());

        var first = FirstMonth(nowUtc, tz);
        var months = Enumerable.Range(0, MonthCount)
            .Select(i => first.AddMonths(i))
            .Select(m => byMonth.TryGetValue((m.Year, m.Month), out var rows)
                ? new MonthStats(m.Year, m.Month, rows.Count, rows.Sum(r => r.DistanceMeters))
                : new MonthStats(m.Year, m.Month, 0, 0))
            .ToList();

        var thisMonthRows = byMonth.GetValueOrDefault(MonthOf(nowUtc, tz)) ?? [];
        var thisMonth = new PeriodStats(
            thisMonthRows.Count,
            thisMonthRows.Sum(r => r.DistanceMeters),
            thisMonthRows.Sum(r => r.ElevationGainMeters),
            thisMonthRows.Sum(r => (long)(r.DurationSeconds ?? 0)));

        return new TrailStatsResponse(data.AllTime, thisMonth, months, data.Longest, tz.Id);
    }

    /// <summary>"Europe/Istanbul" gibi bir saat dilimi adını çözer. Boşsa UTC.</summary>
    public static bool TryResolveTimeZone(string? id, out TimeZoneInfo tz)
    {
        tz = TimeZoneInfo.Utc;
        if (string.IsNullOrWhiteSpace(id)) return true;
        return TimeZoneInfo.TryFindSystemTimeZoneById(id.Trim(), out tz!);
    }

    private static (int Year, int Month) MonthOf(DateTime utc, TimeZoneInfo tz)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), tz);
        return (local.Year, local.Month);
    }

    private static DateTime FirstMonth(DateTime nowUtc, TimeZoneInfo tz)
    {
        var (year, month) = MonthOf(nowUtc, tz);
        return new DateTime(year, month, 1).AddMonths(-(MonthCount - 1));
    }

    private static DateTime ToUtc(DateTime local, TimeZoneInfo tz)
    {
        // Bazı ülkelerde yaz saati gece yarısı başlar: 00:00 hiç yaşanmaz. O zaman 01:00'i al.
        while (tz.IsInvalidTime(local)) local = local.AddHours(1);
        return TimeZoneInfo.ConvertTimeToUtc(local, tz);
    }
}
