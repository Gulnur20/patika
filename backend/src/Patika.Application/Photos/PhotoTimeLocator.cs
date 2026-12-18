using NetTopologySuite.Geometries;
using Patika.Application.Common;
using Patika.Application.Trails;

namespace Patika.Application.Photos;

/// <summary>
/// Fotoğrafın yerini çekilme anından bulur: "11:42'de neredeydim?" sorusunu rotanın saatli
/// noktalarına sorar. Android galeriden seçilen fotoğrafın konumunu uygulamalara sıfırlayarak
/// verdiği için (gizlilik), telefondan gelen fotoğrafların çoğunda yer bilgisi yalnızca böyle bulunur.
/// </summary>
public static class PhotoTimeLocator
{
    /// <summary>
    /// Yürüyüşten biraz önce ya da sonra çekilen fotoğraf (başlangıç noktasında, mola yerinde) da
    /// rotanın ucuna konur. Daha uzak anlar başka bir güne/yere ait sayılır.
    /// </summary>
    public static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(10);

    /// <summary>
    /// İki nokta arasında bundan uzun süre ve <see cref="MaxGapMeters"/>'tan uzun mesafe varsa GPS o arada
    /// kopmuş demektir (tünel, telefon kapandı): aradaki yolu bilmiyoruz, düz çizgiyle tahmin etmiyoruz.
    /// (Uzun süre ama kısa mesafe = mola: orada beklemişiz, tahmin güvenli.)
    /// </summary>
    public static readonly TimeSpan MaxGap = TimeSpan.FromMinutes(15);
    public const double MaxGapMeters = 200;

    /// <summary>Konum bulunamazsa (saat yok, fotoğraf yürüyüş saatlerinin dışında) null.</summary>
    public static Point? Locate(LineString path, IReadOnlyList<DateTime>? times, DateTime takenAtUtc)
    {
        if (times is null || times.Count == 0 || times.Count != path.NumPoints) return null;

        var first = times[0];
        var last = times[^1];
        if (takenAtUtc < first - Tolerance || takenAtUtc > last + Tolerance) return null;
        if (takenAtUtc <= first) return PointAt(path.GetCoordinateN(0));
        if (takenAtUtc >= last) return PointAt(path.GetCoordinateN(times.Count - 1));

        // İkili arama: times[i] <= an < times[i + 1] olan i. (Saatler küçükten büyüğe sıralı saklanıyor.)
        int lo = 0, hi = times.Count - 1;
        while (hi - lo > 1)
        {
            var mid = (lo + hi) / 2;
            if (times[mid] <= takenAtUtc) lo = mid;
            else hi = mid;
        }

        var a = path.GetCoordinateN(lo);
        var b = path.GetCoordinateN(hi);
        var span = times[hi] - times[lo];

        if (span > MaxGap &&
            TrailMetricsCalculator.HaversineMeters(new TrackPointDto(a.Y, a.X), new TrackPointDto(b.Y, b.X)) > MaxGapMeters)
        {
            // GPS kopukluğu: ancak bilinen bir noktaya yakın bir anda çekildiyse oraya koyuyoruz.
            if (takenAtUtc - times[lo] <= Tolerance) return PointAt(a);
            if (times[hi] - takenAtUtc <= Tolerance) return PointAt(b);
            return null;
        }

        // İki nokta arasında sabit hızla yürüdüğümüzü varsayıyoruz (noktalar birkaç saniye arayla).
        var f = span > TimeSpan.Zero ? (takenAtUtc - times[lo]) / span : 0;
        return Geography.Point(a.Y + (b.Y - a.Y) * f, a.X + (b.X - a.X) * f);
    }

    private static Point PointAt(Coordinate c) => Geography.Point(c.Y, c.X);
}
