using System.Text.Json;
using NetTopologySuite.Geometries;
using Patika.Application.Osm;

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

        if (!doc.RootElement.TryGetProperty("elements", out var elements))
            throw new FormatException("Overpass cevabında 'elements' yok. Sorguda [out:json] ve 'out body geom' olmalı.");

        var routes = new List<OsmRoute>();
        foreach (var element in elements.EnumerateArray())
        {
            if (element.GetProperty("type").GetString() != "relation") continue;

            var tags = new Dictionary<string, string>();
            if (element.TryGetProperty("tags", out var tagsJson))
                foreach (var tag in tagsJson.EnumerateObject())
                    tags[tag.Name] = tag.Value.GetString() ?? "";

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
