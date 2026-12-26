using System.Text.Json;
using NetTopologySuite.Geometries;
using Patika.Application.Osm;
using Patika.Application.Points;

namespace Patika.Infrastructure.Osm;

/// <summary>
/// Overpass'in "out body geom" JSON cevabını okur. Her rota (relation) için etiketleri ve
/// her yol parçasının (way) koordinatlarını çıkarır. Tarayıcıdan indirilmiş dosyalar da aynı biçimde.
/// </summary>
public static class OverpassJson
{
    /// <summary>
    /// Bu rollerdeki parçalar ana rotanın parçası değil: alternatif yol, yan gezi, yaklaşma yolu.
    /// Bunları katarsak çizgi dallanır ve tek parça olarak birleştirilemez.
    /// </summary>
    private static readonly HashSet<string> SideRoles =
        new(["alternative", "excursion", "approach", "connection", "link", "platform", "stop", "guidepost"],
            StringComparer.OrdinalIgnoreCase);

    public static async Task<IReadOnlyList<OsmRoute>> ParseAsync(Stream json, CancellationToken ct = default)
    {
        using var doc = await JsonDocument.ParseAsync(json, cancellationToken: ct);

        var elements = Elements(doc);

        var routes = new List<OsmRoute>();
        foreach (var element in elements.EnumerateArray())
        {
            if (element.GetProperty("type").GetString() != "relation") continue;

            var tags = Tags(element);

            var ways = new List<Coordinate[]>();
            if (element.TryGetProperty("members", out var members))
            {
                foreach (var member in members.EnumerateArray())
                {
                    if (member.GetProperty("type").GetString() != "way") continue;
                    if (member.TryGetProperty("role", out var role) && SideRoles.Contains(role.GetString() ?? "")) continue;
                    if (!member.TryGetProperty("geometry", out var geometry)) continue;

                    var coords = geometry.EnumerateArray()
                        .Where(p => p.ValueKind == JsonValueKind.Object) // bazen eksik düğümler null gelir
                        .Select(p => new Coordinate(p.GetProperty("lon").GetDouble(), p.GetProperty("lat").GetDouble()))
                        .ToArray();
                    if (coords.Length >= 2) ways.Add(coords);
                }
            }

            routes.Add(new OsmRoute(element.GetProperty("id").GetInt64(), tags, ways));
        }
        return routes;
    }

    /// <summary>"out center" cevabındaki noktalar: node'un kendi yeri, alanların (way/relation) merkezi.</summary>
    public static async Task<IReadOnlyList<OsmPoint>> ParsePointsAsync(Stream json, CancellationToken ct = default)
    {
        using var doc = await JsonDocument.ParseAsync(json, cancellationToken: ct);

        var points = new List<OsmPoint>();
        foreach (var element in Elements(doc).EnumerateArray())
        {
            var place = element.TryGetProperty("center", out var center) ? center : element;
            if (!place.TryGetProperty("lat", out var lat) || !place.TryGetProperty("lon", out var lon)) continue;
            points.Add(new OsmPoint(
                $"{element.GetProperty("type").GetString()}/{element.GetProperty("id").GetInt64()}",
                Tags(element), lat.GetDouble(), lon.GetDouble()));
        }
        return points;
    }

    /// <summary>
    /// Cevaptaki öğeler. Overpass sorgu yarıda kalınca da "200 OK" döner; hatayı "remark" alanına yazar ve liste
    /// boş ya da eksik gelir. Bunu "burada bir şey yok" sanmayalım.
    /// </summary>
    private static JsonElement Elements(JsonDocument doc)
    {
        if (doc.RootElement.TryGetProperty("remark", out var remark)
            && remark.GetString() is { } text && text.Contains("error", StringComparison.OrdinalIgnoreCase))
            throw new FormatException($"Overpass sorguyu tamamlayamadı: {text}");
        if (!doc.RootElement.TryGetProperty("elements", out var elements))
            throw new FormatException("Overpass cevabında 'elements' yok. Sorguda [out:json] ve 'out body geom' olmalı.");
        return elements;
    }

    private static Dictionary<string, string> Tags(JsonElement element)
    {
        var tags = new Dictionary<string, string>();
        if (element.TryGetProperty("tags", out var json))
            foreach (var tag in json.EnumerateObject())
                tags[tag.Name] = tag.Value.GetString() ?? "";
        return tags;
    }

    /// <summary>
    /// Alandaki su ve mola noktaları. Hangilerinin gösterileceğine MapPointRules.Map karar verir (ör. özel mülk,
    /// otobüs durağı elenir). nwr = node, way, relation: kamp alanları çoğu zaman alan olarak çizilmiş.
    /// </summary>
    public static string PointsQuery(BoundingBox area) =>
        $"""
        [out:json][timeout:180][bbox:{area}];
        (
          nwr["amenity"~"^(drinking_water|shelter)$"];
          nwr["amenity"="fountain"]["drinking_water"="yes"];
          nwr["man_made"~"^(water_tap|water_well)$"]["drinking_water"="yes"];
          node["natural"="spring"];
          nwr["tourism"~"^(camp_site|alpine_hut|wilderness_hut|viewpoint|picnic_site)$"];
        );
        out center;
        """;

    /// <summary>
    /// Alan içindeki yürüyüş rotalarını, parçalarının koordinatlarıyla birlikte isteyen sorgu.
    /// "out body geom": etiketler + üyeler + üyelerin koordinatları. ("out tags" üyeleri GÖNDERMEZ.)
    /// </summary>
    /// <summary>
    /// Alandaki yürüyüş rotaları. Ülke kodu verilirse sadece o ülkenin sınırına giren rotalar: Ege kıyısındaki
    /// bir kare Yunan adalarını da içine alır, ülke alanı (area) onları dışarıda bırakır.
    /// </summary>
    public static string HikingRoutesQuery(BoundingBox area, string? countryCode = null) =>
        countryCode is null
            ? $"""
              [out:json][timeout:180];
              relation["type"="route"]["route"~"^(hiking|foot)$"]({area});
              out body geom;
              """
            : $"""
              [out:json][timeout:180];
              area["ISO3166-1"="{countryCode}"]["admin_level"="2"]->.country;
              relation["type"="route"]["route"~"^(hiking|foot)$"](area.country)({area});
              out body geom;
              """;
}
