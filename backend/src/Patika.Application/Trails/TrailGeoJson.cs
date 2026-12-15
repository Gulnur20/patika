using System.Text.Json.Serialization;
using Patika.Domain.Entities;
using Patika.Domain.Enums;

namespace Patika.Application.Trails;

// GeoJSON: harita kütüphanelerinin ortak dili (https://geojson.org).
// Örnek:
// { "type": "Feature",
//   "bbox": [28.36, 37.21, 28.37, 37.22],
//   "geometry": { "type": "LineString", "coordinates": [[28.3636, 37.2153, 10], ...] },
//   "properties": { "title": "Gökova sahil", ... } }
//
// DİKKAT: GeoJSON'da sıra [boylam, enlem]'dir, yani bildiğimiz "enlem, boylam"ın tersi.

public sealed record GeoJsonLineString(IReadOnlyList<double[]> Coordinates)
{
    [JsonPropertyOrder(-1)]
    public string Type => "LineString";
}

public sealed record TrailFeatureProperties(
    Guid Id,
    string Title,
    Difficulty Difficulty,
    double DistanceMeters,
    double ElevationGainMeters,
    int EstimatedMinutes);

public sealed record TrailFeature(
    double[] Bbox,
    GeoJsonLineString Geometry,
    TrailFeatureProperties Properties)
{
    [JsonPropertyOrder(-1)]
    public string Type => "Feature";
}

public static class TrailGeoJsonMapper
{
    public static TrailFeature ToFeature(Trail trail)
    {
        // İrtifa bilinmiyorsa sadece [boylam, enlem] gönderiyoruz; uydurma 0 metre göndermiyoruz.
        var coordinates = trail.Path.Coordinates
            .Select(c => trail.HasElevation && !double.IsNaN(c.Z)
                ? new[] { c.X, c.Y, c.Z }
                : new[] { c.X, c.Y })
            .ToList();

        // bbox = rotayı içine alan en küçük dikdörtgen: [batı, güney, doğu, kuzey].
        // Telefon haritayı tam bu kutuya yakınlaştıracak.
        var env = trail.Path.EnvelopeInternal;
        double[] bbox = [env.MinX, env.MinY, env.MaxX, env.MaxY];

        return new TrailFeature(
            bbox,
            new GeoJsonLineString(coordinates),
            new TrailFeatureProperties(
                trail.Id,
                trail.Title,
                trail.Difficulty,
                trail.DistanceMeters,
                trail.ElevationGainMeters,
                trail.EstimatedMinutes));
    }
}
