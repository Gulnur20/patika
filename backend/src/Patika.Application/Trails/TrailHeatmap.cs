using NetTopologySuite.Geometries;
using NetTopologySuite.Simplify;

namespace Patika.Application.Trails;

/// <summary>
/// "Nerelerde yürüdüm?" haritası: kullanıcının bütün yürüyüşlerinin çizgileri. Telefon her çizgiyi yarı saydam
/// çizer; aynı yolda ne kadar çok yürünmüşse üst üste binen çizgiler o kadar koyu görünür.
/// </summary>
/// <param name="Lines">Her yürüyüş için [enlem, boylam] noktaları, sadeleştirilmiş.</param>
/// <param name="Bounds">Hepsini içine alan kutu: [güney, batı, kuzey, doğu]. Yürüyüş yoksa null.</param>
public sealed record TrailHeatmapResponse(
    int WalkCount,
    double TotalDistanceMeters,
    IReadOnlyList<double[][]> Lines,
    double[]? Bounds);

/// <summary>Bir yürüyüşün çizgisi ve uzunluğu (veritabanından).</summary>
public sealed record HeatmapWalk(LineString Path, double DistanceMeters);

public static class TrailHeatmapBuilder
{
    /// <summary>
    /// Telefona gidecek toplam nokta sınırı (~300 KB JSON). Haritada çizgi birkaç piksel kalın:
    /// 5 m'lik kıvrımlar zaten görünmez, binlerce noktayı göndermek sadece yavaşlatır.
    /// </summary>
    public const int MaxPoints = 15_000;

    /// <summary>İlk sadeleştirme payı, derece cinsinden (~2 m). Sınır aşılırsa ikiye katlanır.</summary>
    public const double StartTolerance = 0.00002;

    public static TrailHeatmapResponse Build(IReadOnlyList<HeatmapWalk> walks)
    {
        if (walks.Count == 0) return new TrailHeatmapResponse(0, 0, [], null);

        // Douglas-Peucker: çizginin şeklini bozmayan noktaları atar. Toplam sınırın altına inene kadar
        // payı büyütüyoruz; çok yürüyen birinin haritası biraz daha kaba olur ama hep hızlı açılır.
        var tolerance = StartTolerance;
        List<Coordinate[]> simplified;
        while (true)
        {
            simplified = walks.Select(w => Simplify(w.Path, tolerance)).ToList();
            if (simplified.Sum(c => c.Length) <= MaxPoints || tolerance > 0.01) break; // 0,01° ≈ 1 km: daha fazlası anlamsız
            tolerance *= 2;
        }

        var envelope = new Envelope();
        foreach (var walk in walks) envelope.ExpandToInclude(walk.Path.EnvelopeInternal);

        return new TrailHeatmapResponse(
            walks.Count,
            walks.Sum(w => w.DistanceMeters),
            simplified.Select(coords => coords.Select(c => new[] { Round(c.Y), Round(c.X) }).ToArray()).ToList(),
            [Round(envelope.MinY), Round(envelope.MinX), Round(envelope.MaxY), Round(envelope.MaxX)]);
    }

    private static Coordinate[] Simplify(LineString path, double tolerance) =>
        DouglasPeuckerSimplifier.Simplify(path, tolerance).Coordinates;

    /// <summary>5 basamak ≈ 1 m: daha fazlası JSON'u büyütür, haritada fark etmez.</summary>
    private static double Round(double degrees) => Math.Round(degrees, 5);
}
