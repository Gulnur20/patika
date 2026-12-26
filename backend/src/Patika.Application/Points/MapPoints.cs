using Patika.Application.Abstractions;
using Patika.Application.Common;
using Patika.Application.Osm;
using Patika.Domain.Entities;

namespace Patika.Application.Points;

/// <summary>Overpass'ten gelen ham nokta: OSM kimliği ("node/123"), etiketleri ve yeri.</summary>
public sealed record OsmPoint(string Ref, IReadOnlyDictionary<string, string> Tags, double Latitude, double Longitude);

/// <summary>OSM noktalarını veren kaynak (Overpass API). Gerçek kodu Infrastructure'da.</summary>
public interface IOsmPointSource
{
    Task<IReadOnlyList<OsmPoint>> GetPointsAsync(BoundingBox area, CancellationToken ct = default);
}

/// <summary>GET /api/trails/{id}/points cevabındaki bir nokta.</summary>
public sealed record MapPointResponse(
    string Id, MapPointKind Kind, string? Name, bool IsDrinkable, double Latitude, double Longitude, double DistanceFromTrailMeters);

public interface IMapPointRepository
{
    /// <summary>
    /// Alandaki noktaları verilenlerle değiştirir (tek işlemde): tekrar çalıştırmak çoğaltmaz, OSM'den
    /// silinmiş noktalar da gider.
    /// </summary>
    Task ReplaceAreaAsync(BoundingBox area, IReadOnlyCollection<MapPoint> points, CancellationToken ct = default);

    /// <summary>Rotanın çizgisine en fazla bu kadar uzak noktalar, rotaya en yakın olan önce.</summary>
    Task<IReadOnlyList<MapPointResponse>> ListNearTrailAsync(Guid trailId, double maxDistanceMeters, int max, CancellationToken ct = default);

    /// <summary>İçinden rota geçen 1 derecelik kareler: noktalar sadece buralar için istenir.</summary>
    Task<IReadOnlyList<BoundingBox>> ListTrailTilesAsync(CancellationToken ct = default);
}

public static class MapPointRules
{
    /// <summary>Rotadan bu kadar uzağa kadar olan noktalar gösterilir: ~5 dakikalık sapma.</summary>
    public const double MaxDistanceFromTrailMeters = 300;

    /// <summary>Bir rotada en fazla bu kadar nokta: harita emojiyle dolmasın.</summary>
    public const int MaxListed = 60;

    public const int MaxNameLength = 120;

    /// <summary>OSM etiketlerini noktaya çevirir. İşimize yaramayan ya da özel mülkteki noktalarda null.</summary>
    public static MapPoint? Map(OsmPoint p)
    {
        string? Tag(string key) => p.Tags.GetValueOrDefault(key);

        if (Tag("access") is "private" or "no") return null;

        MapPointKind kind;
        var drinkable = false;
        // İçme suyu sorulduğunda "hayır" denmişse çeşme olarak göstermek tehlikeli.
        if (Tag("amenity") is "drinking_water" || Tag("natural") is "spring"
            || (Tag("drinking_water") is "yes" && (Tag("amenity") is "fountain" || Tag("man_made") is "water_tap" or "water_well")))
        {
            if (Tag("drinking_water") is "no") return null;
            kind = MapPointKind.Water;
            drinkable = Tag("amenity") is "drinking_water" || Tag("drinking_water") is "yes";
        }
        else if (Tag("tourism") is "camp_site") kind = MapPointKind.Camp;
        else if (Tag("tourism") is "alpine_hut" or "wilderness_hut") kind = MapPointKind.Shelter;
        // Otobüs durağının üstü de OSM'de "shelter".
        else if (Tag("amenity") is "shelter" && Tag("shelter_type") is not "public_transport") kind = MapPointKind.Shelter;
        else if (Tag("tourism") is "viewpoint") kind = MapPointKind.Viewpoint;
        else if (Tag("tourism") is "picnic_site") kind = MapPointKind.Picnic;
        else return null;

        var name = (Tag("name:tr") ?? Tag("name"))?.Trim();
        if (name is { Length: 0 }) name = null;
        if (name is { Length: > MaxNameLength }) name = name[..MaxNameLength];

        return new MapPoint
        {
            OsmRef = p.Ref,
            Kind = kind,
            Name = name,
            IsDrinkable = drinkable,
            Location = Geography.Point(p.Latitude, p.Longitude)
        };
    }
}

public interface IMapPointImporter
{
    /// <summary>Alanın noktalarını OSM'den alıp veritabanındakilerle değiştirir. Kaydedilen nokta sayısını döner.</summary>
    Task<int> ImportAsync(BoundingBox area, CancellationToken ct = default);
}

public sealed class MapPointImporter(IOsmPointSource source, IMapPointRepository points) : IMapPointImporter
{
    public async Task<int> ImportAsync(BoundingBox area, CancellationToken ct = default)
    {
        var found = await source.GetPointsAsync(area, ct);
        var mapped = found.DistinctBy(p => p.Ref).Select(MapPointRules.Map).OfType<MapPoint>().ToList();
        await points.ReplaceAreaAsync(area, mapped, ct);
        return mapped.Count;
    }
}

public interface ITrailPointService
{
    /// <summary>Rotanın çevresindeki su ve mola noktaları. Rota yoksa ya da görme izni yoksa null.</summary>
    Task<IReadOnlyList<MapPointResponse>?> ListForTrailAsync(Guid trailId, CancellationToken ct = default);
}

public sealed class TrailPointService(ITrailRepository trails, IMapPointRepository points, ICurrentUser currentUser) : ITrailPointService
{
    public async Task<IReadOnlyList<MapPointResponse>?> ListForTrailAsync(Guid trailId, CancellationToken ct = default)
    {
        // Gizli rotanın nereden geçtiği noktalardan anlaşılmasın: rotayla aynı görme kuralı.
        if (await trails.GetAccessAsync(trailId, ct) is not { } access
            || (!access.IsPublic && access.OwnerId != currentUser.UserId))
            return null;
        return await points.ListNearTrailAsync(trailId, MapPointRules.MaxDistanceFromTrailMeters, MapPointRules.MaxListed, ct);
    }
}
