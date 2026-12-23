using System.Globalization;
using NetTopologySuite.Geometries;
using Patika.Domain.Entities;

namespace Patika.Application.Osm;

/// <summary>
/// OpenStreetMap'teki bir yürüyüş rotası (relation). OSM'de rota tek bir çizgi değildir:
/// art arda gelen yol parçalarından (way) oluşur. Ways: her parçanın koordinatları (X = boylam, Y = enlem).
/// </summary>
public sealed record OsmRoute(long Id, IReadOnlyDictionary<string, string> Tags, IReadOnlyList<Coordinate[]> Ways);

/// <summary>Aranacak dikdörtgen alan: güney, batı, kuzey, doğu (Overpass'in sırası).</summary>
public sealed record BoundingBox(double South, double West, double North, double East)
{
    /// <summary>Çok büyük alan Overpass'i yorar ve zaman aşımına düşer. ~1 derece ≈ 100 km.</summary>
    public const double MaxSideDegrees = 1.0;

    /// <summary>"37.0,28.2,37.4,28.6" → güney, batı, kuzey, doğu.</summary>
    public static bool TryParse(string? text, out BoundingBox box, out string? error)
    {
        box = new BoundingBox(0, 0, 0, 0);
        var parts = (text ?? "").Split(',', StringSplitOptions.TrimEntries);
        var numbers = new double[4];
        if (parts.Length != 4 || !parts.Select((p, i) => double.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i])).All(ok => ok))
        {
            error = "Alan 4 sayı olmalı: güney,batı,kuzey,doğu (ör. 37.0,28.2,37.4,28.6)";
            return false;
        }

        box = new BoundingBox(numbers[0], numbers[1], numbers[2], numbers[3]);
        error = box.Validate();
        return error is null;
    }

    public string? Validate()
    {
        if (South is < -90 or > 90 || North is < -90 or > 90) return "Enlem -90 ile 90 arasında olmalı.";
        if (West is < -180 or > 180 || East is < -180 or > 180) return "Boylam -180 ile 180 arasında olmalı.";
        if (South >= North || West >= East) return "Güney < kuzey ve batı < doğu olmalı.";
        // 32.2 - 31.2 = 1.0000000000000036: ondalık hesap kırıntısı "çok büyük" sayılmasın.
        if (North - South > MaxSideDegrees + 1e-9 || East - West > MaxSideDegrees + 1e-9)
            return $"Alan çok büyük: kenarlar en fazla {MaxSideDegrees} derece olabilir. Parça parça aktar.";
        return null;
    }

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{South},{West},{North},{East}");

    /// <summary>Türkiye'yi içine alan dikdörtgen (Ege adaları, Kıbrıs ve komşuların bir kısmı da içinde: ülke filtresiyle kullanılır).</summary>
    public static readonly BoundingBox Turkey = new(35.8, 25.6, 42.2, 44.9);

    /// <summary>
    /// Coğrafi bölgeleri kabaca içine alan dikdörtgenler: aktarımı bölge bölge yapmak için. Sınırlar kesin değil,
    /// komşu bölgeyle biraz örtüşür; örtüşen rotalar ikinci seferde "zaten vardı" diye atlanır.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, BoundingBox> TurkeyRegions = new Dictionary<string, BoundingBox>
    {
        ["ege"] = new(36.3, 25.6, 40.4, 30.7),
        ["marmara"] = new(39.4, 25.6, 42.2, 31.0),
        ["akdeniz"] = new(35.8, 29.2, 38.4, 38.3),
        ["ic-anadolu"] = new(37.0, 30.5, 41.0, 38.5),
        ["karadeniz"] = new(40.3, 31.0, 42.2, 42.6),
        ["dogu-anadolu"] = new(37.5, 37.5, 41.6, 44.9),
        ["guneydogu"] = new(36.6, 36.5, 38.6, 43.5),
    };

    /// <summary>
    /// Alanı en fazla <paramref name="sideDegrees"/> kenarlı karelere böler (güneybatıdan başlayıp satır satır).
    /// Kenardaki kareler kalan kadar küçüktür. Kenar ondalıkları yuvarlanır: 36.8 + 1 = 37.8000000001 olmasın.
    /// </summary>
    public IEnumerable<BoundingBox> Tiles(double sideDegrees = MaxSideDegrees)
    {
        for (var south = South; south < North; south = Math.Round(south + sideDegrees, 6))
            for (var west = West; west < East; west = Math.Round(west + sideDegrees, 6))
                yield return new BoundingBox(
                    south, west,
                    Math.Min(North, Math.Round(south + sideDegrees, 6)),
                    Math.Min(East, Math.Round(west + sideDegrees, 6)));
    }
}

/// <summary>OSM rotalarını veren kaynak (Overpass API). Gerçek kodu Infrastructure'da.</summary>
public interface IOsmRouteSource
{
    /// <param name="countryCode">Verilirse sadece o ülkenin sınırları içindeki rotalar (ISO kodu, ör. "TR").</param>
    Task<IReadOnlyList<OsmRoute>> GetHikingRoutesAsync(BoundingBox area, string? countryCode = null, CancellationToken ct = default);
}

/// <summary>İçe aktarıcının veritabanından tek ihtiyacı: hangileri zaten var, yenileri ekle.</summary>
public interface IOsmTrailStore
{
    Task<HashSet<long>> GetExistingOsmIdsAsync(IReadOnlyCollection<long> osmIds, CancellationToken ct = default);
    Task AddRangeAsync(IReadOnlyCollection<Trail> trails, CancellationToken ct = default);
}

/// <summary>
/// Bir aktarımın özeti: kaç OSM rotası bulundu, kaçı eklendi, bunlardan kaç uygulama rotası
/// (etap) oluştu, kaçı zaten vardı, kaçı neden atlandı.
/// </summary>
public sealed record OsmImportResult(
    int Found, int Imported, int TrailsCreated, int AlreadyExisting, IReadOnlyDictionary<string, int> Skipped)
{
    public int SkippedTotal => Skipped.Values.Sum();
}
