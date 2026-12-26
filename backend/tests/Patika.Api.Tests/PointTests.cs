using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Patika.Application.Osm;
using Patika.Application.Points;
using Patika.Application.Trails;
using Patika.Domain.Entities;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class PointTests(PatikaApiFactory api)
{
    // Diğer testlerden uzak bir yer: Kaçkarlar. Rota 40.80 → 40.81 enleminde kuzeye ~1,1 km.
    private const double Lon = 41.05;
    private static readonly BoundingBox Area = new(40.7, 41.0, 40.9, 41.1);

    private static async Task<Guid> CreateTrailAsync(HttpClient client, bool isPublic = true) =>
        (await (await client.PostAsJsonAsync("/api/trails", new CreateTrailRequest("Noktalı rota", null, null, isPublic,
            [
                new TrackPointDto(40.80, Lon, 10, DateTimeOffset.UtcNow.AddMinutes(-20)),
                new TrackPointDto(40.81, Lon, 30, DateTimeOffset.UtcNow),
            ]), PatikaApiFactory.Json)).Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!.Id;

    private static OsmPoint Point(string id, string key, string value, double lat, double lon) =>
        new(id, new Dictionary<string, string> { [key] = value, ["name"] = id }, lat, lon);

    private sealed class FakeSource(params OsmPoint[] points) : IOsmPointSource
    {
        public Task<IReadOnlyList<OsmPoint>> GetPointsAsync(BoundingBox area, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<OsmPoint>>(points);
    }

    private async Task ImportAsync(params OsmPoint[] points)
    {
        using var scope = api.Services.CreateScope();
        await new MapPointImporter(new FakeSource(points), scope.ServiceProvider.GetRequiredService<IMapPointRepository>())
            .ImportAsync(Area);
    }

    private static async Task<List<MapPointResponse>> ListAsync(HttpClient client, Guid trailId) =>
        (await client.GetFromJsonAsync<List<MapPointResponse>>($"/api/trails/{trailId}/points", PatikaApiFactory.Json))!;

    [Fact]
    public async Task Points_NearTrail_ClosestFirst_AndReimportReplaces()
    {
        var (me, _) = await api.CreateUserClientAsync("noktaci");
        var trailId = await CreateTrailAsync(me);

        // 0,001° boylam burada ≈ 84 m.
        await ImportAsync(
            Point("node/9001", "tourism", "camp_site", 40.805, Lon + 0.002),
            Point("node/9002", "amenity", "drinking_water", 40.805, Lon + 0.0005),
            Point("node/9003", "natural", "spring", 40.805, Lon + 0.01)); // ~840 m: uzak

        var points = await ListAsync(api.CreateClient(), trailId);
        Assert.Equal(["node/9002", "node/9001"], points.Select(p => p.Id));
        Assert.Equal(MapPointKind.Water, points[0].Kind);
        Assert.True(points[0].IsDrinkable);
        Assert.InRange(points[0].DistanceFromTrailMeters, 38, 46);
        Assert.Equal(40.805, points[0].Latitude, 5);

        // OSM'de çeşme silinmiş, kamp yer değiştirmiş: eskisi kalmaz, çoğalmaz.
        await ImportAsync(Point("node/9001", "tourism", "camp_site", 40.806, Lon + 0.001));
        var updated = Assert.Single(await ListAsync(me, trailId));
        Assert.Equal(40.806, updated.Latitude, 5);
    }

    [Fact]
    public async Task PrivateTrail_PointsOnlyForOwner()
    {
        var (owner, _) = await api.CreateUserClientAsync("noktagizli");
        var (other, _) = await api.CreateUserClientAsync("noktabaska");
        var trailId = await CreateTrailAsync(owner, isPublic: false);

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/trails/{trailId}/points")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/trails/{trailId}/points")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/trails/{Guid.NewGuid()}/points")).StatusCode);
    }

    [Fact]
    public async Task TrailTiles_IncludeTheTilesTrailsPassThrough()
    {
        var (me, _) = await api.CreateUserClientAsync("noktakare");
        await CreateTrailAsync(me);
        using var scope = api.Services.CreateScope();

        var tiles = await scope.ServiceProvider.GetRequiredService<IMapPointRepository>().ListTrailTilesAsync();

        Assert.Contains(new BoundingBox(40, 41, 41, 42), tiles);
        Assert.Equal(tiles.Count, tiles.Distinct().Count());
        Assert.All(tiles, t => Assert.Null(t.Validate()));
    }

    [Fact]
    public async Task Pace_NeedsThreeWalks_ThenGivesFactor()
    {
        var (me, _) = await api.CreateUserClientAsync("tempolu");
        await CreateTrailAsync(me);
        await CreateTrailAsync(me);
        var before = await me.GetFromJsonAsync<PersonalPaceResponse>("/api/trails/mine/pace");
        Assert.Equal(new PersonalPaceResponse(null, 2), before);

        await CreateTrailAsync(me);
        var after = await me.GetFromJsonAsync<PersonalPaceResponse>("/api/trails/mine/pace");

        // Tahmin 15 dk (1,1 km + 20 m yokuş), gerçek 20 dk.
        Assert.Equal(3, after!.WalkCount);
        Assert.InRange(after.Factor!.Value, 1.3, 1.4);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/trails/mine/pace")).StatusCode);
    }
}
