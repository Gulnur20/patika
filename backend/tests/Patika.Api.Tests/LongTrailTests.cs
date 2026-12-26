using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using NetTopologySuite.Geometries;
using Patika.Application.LongTrails;
using Patika.Application.Osm;
using Patika.Application.Trails;

namespace Patika.Api.Tests;

/// <summary>Uzun parkurlar: etapların gruplanması ve "yürüdüm" işaretleri.</summary>
[Collection(ApiCollection.Name)]
public class LongTrailTests(PatikaApiFactory api)
{
    // Diğer testlerden uzak: Van çevresi. Parkur 38.00 → 38.36 enleminde kuzeye ~40 km, ~10 km'lik 4 etap.
    private const double Lon = 43.6;
    private const double Lat = 38.0;

    /// <summary>
    /// Yol hafif kıvrımlı: GEOS 3.9.0 (postgis:16-3.4) tam kuzey-güney düz çizginin bir alanla kesişimini boş veriyor.
    /// Gerçek patikalarda böyle çizgi yok.
    /// </summary>
    private static double Bend(double lon, double lat) => lon + 0.002 * Math.Sin((lat - Lat) * 60);

    private async Task<LongTrailDetails> ImportAsync(HttpClient client, long osmId, string name, double lon)
    {
        using var scope = api.Services.CreateScope();
        var line = Enumerable.Range(0, 361).Select(i => new Coordinate(Bend(lon, Lat + i * 0.001), Lat + i * 0.001)).ToArray();
        await scope.ServiceProvider.GetRequiredService<IOsmTrailImporter>()
            .ImportAsync([new OsmRoute(osmId, new Dictionary<string, string> { ["name"] = name }, [line])]);
        return await GetAsync(client, name);
    }

    private static async Task<LongTrailDetails> GetAsync(HttpClient client, string name) =>
        (await client.GetFromJsonAsync<LongTrailDetails>($"/api/long-trails/{LongTrailGrouper.KeyOf(name)}", PatikaApiFactory.Json))!;

    /// <summary>fromLat'tan toLat'a yürüyüş; offsetLon kadar yandan (0,0005° ≈ 44 m).</summary>
    private static async Task<TrailDetailsResponse> WalkAsync(HttpClient client, double lon, double fromLat, double toLat,
        double offsetLon = 0.0005, bool withTimes = true)
    {
        var start = DateTimeOffset.UtcNow.AddHours(-5);
        var points = Enumerable.Range(0, 201).Select(i => new TrackPointDto(
            fromLat + (toLat - fromLat) * i / 200, Bend(lon, fromLat + (toLat - fromLat) * i / 200) + offsetLon, 100, withTimes ? start.AddMinutes(i) : null)).ToList();
        var res = await client.PostAsJsonAsync("/api/trails", new CreateTrailRequest("Etap yürüyüşü", null, null, false, points), PatikaApiFactory.Json);
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!;
    }

    [Fact]
    public async Task SavedWalk_MarksTheStagesItCovers()
    {
        var (me, _) = await api.CreateUserClientAsync("parkurcu");
        var (other, _) = await api.CreateUserClientAsync("parkurbaska");
        var trail = await ImportAsync(me, 990001, "Van Deneme Yolu", Lon);
        Assert.Equal(4, trail.Trail.StageCount);
        Assert.Equal(0, trail.Trail.WalkedStageCount);

        // İlk etap baştan sona, ikincinin sadece yarısı.
        var stage = 0.36 / 4;
        var walk = await WalkAsync(me, Lon, Lat, Lat + stage * 1.5);

        Assert.Equal([trail.Stages[0].Title], walk.CompletedStages!);
        var mine = await GetAsync(me, "Van Deneme Yolu");
        Assert.Equal(1, mine.Trail.WalkedStageCount);
        Assert.InRange(mine.Trail.WalkedDistanceMeters, 9_000, 11_000);
        Assert.NotNull(mine.Stages[0].WalkedAt);
        Assert.Null(mine.Stages[1].WalkedAt);

        // Aynı etabı tekrar yürümek yeni bir şey bitirmez; başkasının ilerlemesi etkilenmez.
        Assert.Empty((await WalkAsync(me, Lon, Lat, Lat + stage)).CompletedStages!);
        Assert.Equal(0, (await GetAsync(other, "Van Deneme Yolu")).Trail.WalkedStageCount);

        var list = await me.GetFromJsonAsync<List<LongTrailSummary>>("/api/long-trails", PatikaApiFactory.Json);
        Assert.Equal(1, list!.Single(t => t.Key == "van-deneme-yolu").WalkedStageCount);
    }

    [Fact]
    public async Task FarAwayOrUntimedTrack_MarksNothing()
    {
        var (me, _) = await api.CreateUserClientAsync("parkuruzak");
        await ImportAsync(me, 990002, "Uzak Deneme Yolu", Lon + 0.2);

        Assert.Empty((await WalkAsync(me, Lon + 0.2, Lat, Lat + 0.09, offsetLon: 0.0025)).CompletedStages!); // ~220 m yandan
        Assert.Empty((await WalkAsync(me, Lon + 0.2, Lat, Lat + 0.09, withTimes: false)).CompletedStages!); // yürünmemiş çizgi
        Assert.Equal(0, (await GetAsync(me, "Uzak Deneme Yolu")).Trail.WalkedStageCount);
    }

    [Fact]
    public async Task MarkByHand_AndUndo()
    {
        var (me, _) = await api.CreateUserClientAsync("parkurelle");
        var trail = await ImportAsync(me, 990003, "Elle Deneme Yolu", Lon + 0.4);
        var url = $"/api/trails/{trail.Stages[2].TrailId}/walked";

        Assert.Equal(HttpStatusCode.NoContent, (await me.PutAsync(url, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await me.PutAsync(url, null)).StatusCode); // iki kez basmak hata değil
        Assert.NotNull((await GetAsync(me, "Elle Deneme Yolu")).Stages[2].WalkedAt);

        Assert.Equal(HttpStatusCode.NoContent, (await me.DeleteAsync(url)).StatusCode);
        Assert.Equal(0, (await GetAsync(me, "Elle Deneme Yolu")).Trail.WalkedStageCount);

        // Kullanıcı rotaları parkur etabı değil; girişsiz işaretlenemez; olmayan parkur 404.
        var own = await WalkAsync(me, Lon + 0.6, Lat, Lat + 0.02);
        Assert.Equal(HttpStatusCode.NotFound, (await me.PutAsync($"/api/trails/{own.Id}/walked", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().PutAsync(url, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await me.GetAsync("/api/long-trails/yok")).StatusCode);
    }
}
