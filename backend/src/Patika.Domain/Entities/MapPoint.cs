using NetTopologySuite.Geometries;

namespace Patika.Domain.Entities;

/// <summary>Yolda işe yarayan yer türleri.</summary>
public enum MapPointKind
{
    Water = 1,     // çeşme, içme suyu, kaynak
    Camp = 2,      // kamp alanı
    Shelter = 3,   // barınak, dağ evi
    Viewpoint = 4, // manzara noktası
    Picnic = 5     // piknik yeri
}

/// <summary>
/// OpenStreetMap'teki bir su ya da mola noktası. Hiçbir rotaya bağlı değil: "rotanın yakınındakiler"
/// PostGIS ile bulunur, böylece sonradan kaydedilen rotalarda da görünür.
/// </summary>
public class MapPoint
{
    /// <summary>OSM'deki kimliği: "node/123", "way/45". Aynı nokta iki kez eklenmesin diye anahtar.</summary>
    public required string OsmRef { get; set; }

    public MapPointKind Kind { get; set; }
    public string? Name { get; set; }

    /// <summary>Su için: OSM'de içilebilir diye işaretli mi? Doğal kaynaklarda çoğu zaman bilinmez (false).</summary>
    public bool IsDrinkable { get; set; }

    public required Point Location { get; set; }
}
