using Patika.Domain.Enums;

namespace Patika.Application.Trails;

/// <summary>
/// GPS noktalarından km, yokuş, süre ve zorluk hesaplar.
/// Veritabanına ya da internete ihtiyacı yok: sadece matematik, bu yüzden kolayca test edilir.
/// </summary>
public static class TrailMetricsCalculator
{
    private const double EarthRadiusMeters = 6_371_000;

    /// <summary>
    /// GPS irtifası birkaç metre "titrer". Bu eşikten küçük iniş-çıkışları yokuş saymıyoruz,
    /// yoksa düz bir sahil yürüyüşü bile yüzlerce metre tırmanış gibi görünürdü.
    /// </summary>
    public const double ElevationNoiseThresholdMeters = 3;

    public static TrailMetrics Calculate(IReadOnlyList<TrackPointDto> points)
    {
        var distance = 0d;
        for (var i = 1; i < points.Count; i++)
            distance += HaversineMeters(points[i - 1], points[i]);

        var gain = ElevationGain(points.Where(p => p.Elevation.HasValue).Select(p => p.Elevation!.Value));
        var duration = DurationSeconds(points);

        return new TrailMetrics(
            DistanceMeters: Math.Round(distance, 1),
            ElevationGainMeters: Math.Round(gain, 1),
            DurationSeconds: duration,
            EstimatedMinutes: EstimateMinutes(distance, gain),
            SuggestedDifficulty: SuggestDifficulty(distance, gain));
    }

    /// <summary>
    /// İki nokta arasındaki mesafe (Haversine formülü). Dünya'yı küre kabul eder;
    /// yürüyüş mesafelerinde hata payı binde birkaç civarında.
    /// </summary>
    public static double HaversineMeters(TrackPointDto a, TrackPointDto b)
    {
        var lat1 = ToRadians(a.Latitude);
        var lat2 = ToRadians(b.Latitude);
        var dLat = lat2 - lat1;
        var dLon = ToRadians(b.Longitude - a.Longitude);

        var h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
              + Math.Cos(lat1) * Math.Cos(lat2) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

        return 2 * EarthRadiusMeters * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    /// <summary>
    /// Toplam tırmanış. Bir "referans yükseklik" tutuyoruz: eşiği aşan her yükselişi
    /// tırmanışa ekleyip referansı oraya taşıyoruz, inişte referansı aşağı çekiyoruz.
    /// </summary>
    public static double ElevationGain(IEnumerable<double> elevations)
    {
        double? reference = null;
        var gain = 0d;

        foreach (var elevation in elevations)
        {
            if (reference is null) { reference = elevation; continue; }

            var diff = elevation - reference.Value;
            if (diff >= ElevationNoiseThresholdMeters)
            {
                gain += diff;
                reference = elevation;
            }
            else if (diff < 0)
            {
                reference = elevation;
            }
        }

        return gain;
    }

    /// <summary>
    /// Naismith kuralı: düzde saatte 5 km, her 100 m tırmanış için +10 dakika.
    /// Dağcıların 1892'den beri kullandığı basit ama işe yarayan bir tahmin.
    /// </summary>
    public static int EstimateMinutes(double distanceMeters, double elevationGainMeters)
    {
        var flatMinutes = distanceMeters / 1000 / 5 * 60;
        var climbMinutes = elevationGainMeters / 100 * 10;
        return (int)Math.Round(flatMinutes + climbMinutes);
    }

    public static Difficulty SuggestDifficulty(double distanceMeters, double elevationGainMeters)
    {
        var km = distanceMeters / 1000;

        if (km > 12 || elevationGainMeters > 600) return Difficulty.Hard;
        if (km > 6 || elevationGainMeters > 250) return Difficulty.Moderate;
        return Difficulty.Easy;
    }

    private static int? DurationSeconds(IReadOnlyList<TrackPointDto> points)
    {
        var times = points.Where(p => p.Time.HasValue).Select(p => p.Time!.Value).ToList();
        if (times.Count < 2) return null;

        var seconds = (times.Max() - times.Min()).TotalSeconds;
        return seconds > 0 ? (int)Math.Round(seconds) : null;
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180;
}
