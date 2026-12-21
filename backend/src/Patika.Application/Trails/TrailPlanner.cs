using NetTopologySuite.Geometries;
using Patika.Application.Common;
using Patika.Application.Elevation;
using Patika.Domain.Enums;

namespace Patika.Application.Trails;

/// <summary>Haritada dokunulan bir nokta.</summary>
public sealed record PlanPoint(double Latitude, double Longitude);

/// <summary>
/// POST /api/trails/plan: haritada çizilen rota. Noktalar arası düz çizgi; telefon kullanıcının
/// patikayı takip ederek sık nokta koymasını bekler (harita topoğrafik, patikalar görünüyor).
/// </summary>
public sealed record PlanTrailRequest(
    string Title,
    string? Description,
    Difficulty? Difficulty,
    bool IsPublic,
    IReadOnlyList<PlanPoint> Points);

/// <summary>Başarılıysa Trail dolu; değilse Errors (alan adı → mesajlar).</summary>
public sealed record PlanTrailResult(TrailDetailsResponse? Trail, Dictionary<string, string[]> Errors);

public interface ITrailPlanService
{
    /// <summary>Çizilen rotayı yükseklik bilgisiyle birlikte "planlanan rota" olarak kaydeder.</summary>
    Task<PlanTrailResult> PlanAsync(PlanTrailRequest request, CancellationToken ct = default);
}

/// <summary>Çizilen rotayı sıklaştırma ve kurallar. Saf hesap: test edilebilir, dış servis yok.</summary>
public static class TrailPlanner
{
    public const int MaxPoints = 500;
    public const double MaxLengthMeters = 100_000;

    /// <summary>
    /// Yükseklik için en fazla bu kadar nokta sorulur (~3 istek, birkaç saniye). Kısa rotada her 30 m'de
    /// bir (SRTM'nin çözünürlüğü), uzun rotada daha seyrek: 30 km'de ~100 m'de bir.
    /// </summary>
    public const int MaxSamples = 300;

    public static Dictionary<string, string[]> Validate(PlanTrailRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        var points = request.Points ?? [];

        if (points.Count < 2)
            errors["points"] = [Lang.Pick("Haritada en az iki nokta işaretle.", "Mark at least two points on the map.")];
        else if (points.Count > MaxPoints)
            errors["points"] = [Lang.Pick($"Rota en fazla {MaxPoints} noktadan oluşabilir.", $"A route can have at most {MaxPoints} points.")];
        else if (points.Any(p => p is null || p.Latitude is < -90 or > 90 || p.Longitude is < -180 or > 180))
            errors["points"] = [Lang.Pick("Enlem -90..90, boylam -180..180 arasında olmalı.", "Latitude must be -90..90 and longitude -180..180.")];
        else
        {
            var length = LengthMeters(points);
            if (length < 10)
                errors["points"] = [Lang.Pick("Rota çok kısa.", "The route is too short.")];
            else if (length > MaxLengthMeters)
                errors["points"] = [Lang.Pick($"Rota en fazla {MaxLengthMeters / 1000:0} km olabilir.", $"A route can be at most {MaxLengthMeters / 1000:0} km.")];
        }

        CreateTrailValidator.ValidateDetails(errors, request.Title, request.Description, request.Difficulty);
        return errors;
    }

    public static double LengthMeters(IReadOnlyList<PlanPoint> points)
    {
        var total = 0d;
        for (var i = 1; i < points.Count; i++) total += Distance(points[i - 1], points[i]);
        return total;
    }

    /// <summary>Kaç metrede bir yükseklik sorulacağı: en az 30 m, toplam en fazla MaxSamples nokta.</summary>
    public static double SpacingFor(double lengthMeters) =>
        Math.Max(ElevationEnricher.SampleSpacingMeters, lengthMeters / (MaxSamples - 1));

    /// <summary>
    /// Noktalar arasını en fazla "spacing" metrede bir ara noktayla doldurur. Dokunulan noktalar aynen kalır
    /// (rotanın şekli onlar); ara noktalar yükseklik profilinin inişini çıkışını yakalamak için.
    /// </summary>
    public static List<PlanPoint> Densify(IReadOnlyList<PlanPoint> points, double spacingMeters)
    {
        var result = new List<PlanPoint> { points[0] };
        for (var i = 1; i < points.Count; i++)
        {
            var (a, b) = (points[i - 1], points[i]);
            var steps = (int)Math.Ceiling(Distance(a, b) / spacingMeters);
            for (var s = 1; s < steps; s++)
            {
                var t = (double)s / steps;
                // Kısa parçalarda (en fazla birkaç km) enlem-boylam üzerinde doğrusal ara nokta yeterince doğru.
                result.Add(new PlanPoint(a.Latitude + t * (b.Latitude - a.Latitude), a.Longitude + t * (b.Longitude - a.Longitude)));
            }
            result.Add(b);
        }
        return result;
    }

    private static double Distance(PlanPoint a, PlanPoint b) =>
        TrailMetricsCalculator.HaversineMeters(new TrackPointDto(a.Latitude, a.Longitude), new TrackPointDto(b.Latitude, b.Longitude));
}

/// <summary>
/// Gizlilik: yükseklik için sadece çizilen rotanın noktaları (hesap bilgisi olmadan) yükseklik servisine
/// gönderilir; bu, gizlilik politikasında yazıyor. Kaydedilmiş yürüyüşler hiçbir zaman gönderilmez.
/// </summary>
public sealed class TrailPlanService(IElevationSource elevation, ITrailService trails) : ITrailPlanService
{
    /// <summary>Yükseklik servisi yavaşsa ya da günlük sınırı dolduysa rota yüksekliksiz kaydedilir.</summary>
    public static readonly TimeSpan ElevationTimeout = TimeSpan.FromSeconds(20);

    public async Task<PlanTrailResult> PlanAsync(PlanTrailRequest request, CancellationToken ct = default)
    {
        var errors = TrailPlanner.Validate(request);
        if (errors.Count > 0) return new PlanTrailResult(null, errors);

        var points = TrailPlanner.Densify(request.Points, TrailPlanner.SpacingFor(TrailPlanner.LengthMeters(request.Points)));
        var elevations = await TryGetElevationsAsync(points, ct);

        var trail = await trails.CreatePlannedAsync(new CreateTrailRequest(
            request.Title,
            request.Description,
            request.Difficulty,
            request.IsPublic,
            points.Select((p, i) => new TrackPointDto(p.Latitude, p.Longitude, elevations?[i])).ToList()), ct);
        return new PlanTrailResult(trail, []);
    }

    private async Task<IReadOnlyList<double?>?> TryGetElevationsAsync(List<PlanPoint> points, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(ElevationTimeout);
        try
        {
            var found = await elevation.GetElevationsAsync(
                points.Select(p => new Coordinate(p.Longitude, p.Latitude)).ToList(), timeout.Token);
            // Deniz gibi verisiz noktalar null kalır; TrailService onları komşularından doldurur.
            return found.Count == points.Count && found.Any(e => e is not null) ? found : null;
        }
        catch (Exception e) when (e is HttpRequestException or FormatException
                                      || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            return null; // yüksekliksiz kaydet: yokuş "bilinmiyor" görünür, rota yine kullanılabilir
        }
    }
}
