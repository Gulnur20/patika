using NetTopologySuite.Geometries;
using Patika.Application.Common;
using Patika.Application.Trails;
using Patika.Domain.Entities;

namespace Patika.Application.Elevation;

/// <summary>Noktaların yerden yüksekliğini veren servis (sayısal yükseklik modeli). Gerçek kodu Infrastructure'da.</summary>
public interface IElevationSource
{
    /// <summary>Her nokta için metre cinsinden yükseklik; veri yoksa (ör. deniz) null. Sonuç girdiyle aynı sırada.</summary>
    Task<IReadOnlyList<double?>> GetElevationsAsync(IReadOnlyList<Coordinate> points, CancellationToken ct = default);
}

public interface IElevationStore
{
    /// <summary>İrtifası olmayan OpenStreetMap rotaları. Kullanıcı kayıtları dahil DEĞİL (bkz. ElevationEnricher).</summary>
    Task<IReadOnlyList<Trail>> GetOsmTrailsWithoutElevationAsync(int limit, CancellationToken ct = default);

    Task UpdateAsync(Trail trail, CancellationToken ct = default);
}

public sealed record ElevationEnrichResult(int Checked, int Enriched, int NoData);

public interface IElevationEnricher
{
    Task<ElevationEnrichResult> EnrichAsync(int limit, Action<Trail>? onEnriched = null, CancellationToken ct = default);
}

/// <summary>
/// OpenStreetMap'te irtifa yok; bu yüzden OSM rotalarının yokuşu "bilinmiyor" ve zorluğu sadece
/// mesafeden tahmin ediliyordu. Burada her rotanın noktalarına uydu ölçümlü yükseklik (SRTM) eklenir,
/// yokuş/süre/zorluk yeniden hesaplanır.
///
/// Gizlilik: sadece zaten herkese açık olan OSM rotaları dış servise gönderilir. Kullanıcıların kendi
/// kayıtları (gizli olabilir) gönderilmez; onlarda telefonun GPS irtifası zaten var.
/// </summary>
public sealed class ElevationEnricher(IElevationSource source, IElevationStore store) : IElevationEnricher
{
    /// <summary>
    /// Bu kadar metrede bir nokta sorulur. SRTM'nin çözünürlüğü ~30 m: daha sık sormak yeni bilgi
    /// getirmez, sadece istek sayısını (ve servisin günlük sınırını) tüketir.
    /// </summary>
    public const double SampleSpacingMeters = 30;

    public async Task<ElevationEnrichResult> EnrichAsync(int limit, Action<Trail>? onEnriched = null, CancellationToken ct = default)
    {
        var trails = await store.GetOsmTrailsWithoutElevationAsync(limit, ct);
        var enriched = 0;
        var noData = 0;

        // Rota rota ilerleyip her birini hemen kaydediyoruz: yarıda kesilirse (günlük sınır, internet)
        // tekrar çalıştırınca kaldığı yerden devam eder.
        foreach (var trail in trails)
        {
            var coords = trail.Path.Coordinates;
            var sampleIndexes = SampleIndexes(coords, SampleSpacingMeters);
            var sampled = await source.GetElevationsAsync(sampleIndexes.Select(i => coords[i]).ToList(), ct);

            if (sampled.All(e => e is null))
            {
                noData++;
                continue;
            }

            Apply(trail, Interpolate(coords, sampleIndexes, sampled));
            await store.UpdateAsync(trail, ct);
            enriched++;
            onEnriched?.Invoke(trail);
        }

        return new ElevationEnrichResult(trails.Count, enriched, noData);
    }

    /// <summary>Rotayı yeni irtifalarla günceller: çizginin Z'leri, yokuş, tahmini süre, zorluk.</summary>
    public static void Apply(Trail trail, double[] elevations)
    {
        var coords = trail.Path.Coordinates;
        trail.Path = Geography.Factory.CreateLineString(
            coords.Select((c, i) => new CoordinateZ(c.X, c.Y, Math.Round(elevations[i], 1))).ToArray<Coordinate>());
        trail.HasElevation = true;
        trail.ElevationGainMeters = Math.Round(TrailMetricsCalculator.ElevationGain(elevations), 1);
        trail.EstimatedMinutes = TrailMetricsCalculator.EstimateMinutes(trail.DistanceMeters, trail.ElevationGainMeters);

        // Yokuş bilgisi zorluğu sadece artırabilir. Eski zorluk ya mesafeden tahmindi (yokuşsuz, yani
        // en düşük ihtimal) ya da OSM'nin sac_scale etiketinden geldi (bir insanın değerlendirmesi):
        // ikisini de aşağı çekmek için bir sebep yok.
        var suggested = TrailMetricsCalculator.SuggestDifficulty(trail.DistanceMeters, trail.ElevationGainMeters);
        if (suggested > trail.Difficulty) trail.Difficulty = suggested;
    }

    /// <summary>
    /// Hangi noktaların sorulacağı: ilk nokta, sonra bir öncekinden en az "spacing" metre uzaktaki
    /// her nokta, ve son nokta. Çizgi zaten seyrekse hepsi sorulur.
    /// </summary>
    public static List<int> SampleIndexes(IReadOnlyList<Coordinate> coords, double spacingMeters)
    {
        var indexes = new List<int> { 0 };
        var sinceLast = 0d;
        for (var i = 1; i < coords.Count - 1; i++)
        {
            sinceLast += Distance(coords[i - 1], coords[i]);
            if (sinceLast >= spacingMeters)
            {
                indexes.Add(i);
                sinceLast = 0;
            }
        }
        if (coords.Count > 1) indexes.Add(coords.Count - 1);
        return indexes;
    }

    /// <summary>
    /// Sorulmayan noktaların irtifası, iki yanındaki sorulmuş noktalar arasında mesafeye göre doğrusal
    /// tahmin edilir. Servisin boş döndüğü noktalar (null) önce en yakın bilinen değerle doldurulur.
    /// </summary>
    public static double[] Interpolate(IReadOnlyList<Coordinate> coords, IReadOnlyList<int> sampleIndexes, IReadOnlyList<double?> sampled)
    {
        var known = TrailService.FillMissingElevations(
            sampleIndexes.Select((idx, k) => new TrackPointDto(coords[idx].Y, coords[idx].X, sampled[k])).ToList())
            ?? throw new ArgumentException("En az bir irtifa değeri gerekli.", nameof(sampled));

        // Her noktanın başlangıçtan uzaklığı (ara değer bulmak için).
        var along = new double[coords.Count];
        for (var i = 1; i < coords.Count; i++) along[i] = along[i - 1] + Distance(coords[i - 1], coords[i]);

        var result = new double[coords.Count];
        for (var k = 0; k < sampleIndexes.Count; k++)
        {
            var from = sampleIndexes[k];
            result[from] = known[k];
            if (k == sampleIndexes.Count - 1) break;

            var to = sampleIndexes[k + 1];
            var span = along[to] - along[from];
            for (var i = from + 1; i < to; i++)
            {
                var t = span > 0 ? (along[i] - along[from]) / span : 0;
                result[i] = known[k] + t * (known[k + 1] - known[k]);
            }
        }
        return result;
    }

    private static double Distance(Coordinate a, Coordinate b) =>
        TrailMetricsCalculator.HaversineMeters(new TrackPointDto(a.Y, a.X), new TrackPointDto(b.Y, b.X));
}
