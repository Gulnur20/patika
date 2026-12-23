using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Patika.Application.Osm;
using Patika.Infrastructure.Osm;

namespace Patika.Infrastructure.Tests;

public class OverpassJsonTests
{
    // Overpass'in gerçek "out body geom" cevabının kısaltılmış hali.
    private const string Sample = """
        {
          "version": 0.6,
          "elements": [
            {
              "type": "relation",
              "id": 1234567,
              "tags": { "type": "route", "route": "hiking", "name": "Kelebekler Vadisi", "sac_scale": "mountain_hiking" },
              "members": [
                { "type": "way", "ref": 1, "role": "",
                  "geometry": [ { "lat": 36.50, "lon": 29.10 }, { "lat": 36.51, "lon": 29.10 } ] },
                { "type": "way", "ref": 2, "role": "forward",
                  "geometry": [ { "lat": 36.51, "lon": 29.10 }, null, { "lat": 36.52, "lon": 29.11 } ] },
                { "type": "way", "ref": 3, "role": "alternative",
                  "geometry": [ { "lat": 36.50, "lon": 29.10 }, { "lat": 36.50, "lon": 29.20 } ] },
                { "type": "node", "ref": 9, "role": "guidepost", "lat": 36.50, "lon": 29.10 }
              ]
            },
            { "type": "relation", "id": 99, "members": [] },
            { "type": "way", "id": 5, "tags": {} }
          ]
        }
        """;

    private static Task<IReadOnlyList<OsmRoute>> Parse(string json) =>
        OverpassJson.ParseAsync(new MemoryStream(Encoding.UTF8.GetBytes(json)));

    [Fact]
    public async Task Parse_ReadsRelationsWithTagsAndWayGeometry()
    {
        var routes = await Parse(Sample);

        Assert.Equal([1234567L, 99L], routes.Select(r => r.Id));
        var route = routes[0];
        Assert.Equal("Kelebekler Vadisi", route.Tags["name"]);
        Assert.Equal("mountain_hiking", route.Tags["sac_scale"]);

        // "alternative" parça ve "node" üye alınmaz; eksik (null) nokta atlanır.
        Assert.Equal(2, route.Ways.Count);
        Assert.Equal(2, route.Ways[1].Length);
        Assert.Equal(29.10, route.Ways[0][0].X); // X = boylam
        Assert.Equal(36.50, route.Ways[0][0].Y); // Y = enlem
    }

    [Fact]
    public async Task Parse_RouteWithoutTagsOrMembers_HasEmptyLists()
    {
        var route = (await Parse(Sample))[1];

        Assert.Empty(route.Tags);
        Assert.Empty(route.Ways);
    }

    [Fact]
    public async Task Parse_NotOverpassJson_Throws()
    {
        await Assert.ThrowsAsync<FormatException>(() => Parse("""{ "hello": 1 }"""));
    }

    [Fact]
    public void Query_UsesBoundingBoxInOverpassOrder()
    {
        var query = OverpassJson.HikingRoutesQuery(new BoundingBox(37.0, 28.2, 37.4, 28.6));

        Assert.Contains("(37,28.2,37.4,28.6)", query);
        // "out tags" üyeleri göndermez; o zaman hiçbir rotanın çizgisi gelmez (gerçek veriyle yaşandı).
        Assert.Contains("out body geom;", query);
        Assert.Contains("[out:json]", query);
    }
}

public class OverpassClientTests
{
    /// <summary>Sırayla önceden belirlenmiş cevapları veren sahte sunucu.</summary>
    private sealed class ScriptedHandler(params HttpResponseMessage[] responses) : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses = new(responses);
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(_responses.Dequeue());
        }
    }

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static OverpassClient Client(ScriptedHandler handler, int maxRetries = 2) =>
        new(new HttpClient(handler),
            Options.Create(new OsmOptions { MaxRetries = maxRetries, FirstRetryDelaySeconds = 0 }),
            NullLogger<OverpassClient>.Instance);

    private static readonly BoundingBox Area = new(37.0, 28.2, 37.4, 28.6);

    [Fact]
    public async Task ServerBusy_ThenOk_Retries()
    {
        var handler = new ScriptedHandler(
            new HttpResponseMessage(HttpStatusCode.GatewayTimeout),
            new HttpResponseMessage(HttpStatusCode.TooManyRequests),
            Json("""{ "elements": [ { "type": "relation", "id": 1, "members": [] } ] }"""));

        var routes = await Client(handler).GetHikingRoutesAsync(Area);

        Assert.Equal(3, handler.Calls);
        Assert.Single(routes);
    }

    [Fact]
    public async Task ServerStaysBusy_GivesUpAfterMaxRetries()
    {
        var handler = new ScriptedHandler(
            new HttpResponseMessage(HttpStatusCode.GatewayTimeout),
            new HttpResponseMessage(HttpStatusCode.GatewayTimeout),
            new HttpResponseMessage(HttpStatusCode.GatewayTimeout));

        await Assert.ThrowsAsync<HttpRequestException>(() => Client(handler, maxRetries: 2).GetHikingRoutesAsync(Area));
        Assert.Equal(3, handler.Calls); // ilk deneme + 2 tekrar
    }

    [Fact]
    public async Task BadRequest_IsNotRetried()
    {
        var handler = new ScriptedHandler(new HttpResponseMessage(HttpStatusCode.BadRequest));

        await Assert.ThrowsAsync<HttpRequestException>(() => Client(handler).GetHikingRoutesAsync(Area));
        Assert.Equal(1, handler.Calls);
    }
}

public class CountryImportTests
{
    [Fact]
    public void Query_WithCountry_LimitsToCountryArea()
    {
        var query = OverpassJson.HikingRoutesQuery(new BoundingBox(37.0, 26.0, 38.0, 27.0), "TR");

        Assert.Contains("""area["ISO3166-1"="TR"]["admin_level"="2"]->.country;""", query);
        Assert.Contains("(area.country)(37,26,38,27)", query);
        Assert.Contains("out body geom;", query);
    }

    [Fact]
    public void Regions_AreValidAndInsideTurkey()
    {
        var tr = BoundingBox.Turkey;
        Assert.Equal(7, BoundingBox.TurkeyRegions.Count);
        Assert.All(BoundingBox.TurkeyRegions.Values, r =>
        {
            Assert.True(r.South >= tr.South && r.West >= tr.West && r.North <= tr.North && r.East <= tr.East, r.ToString());
            Assert.All(r.Tiles(), t => Assert.Null(t.Validate()));
        });
    }

    [Fact]
    public void Tiles_CoverWholeAreaWithoutGapsOrOverlap()
    {
        var tiles = BoundingBox.Turkey.Tiles().ToList();

        Assert.All(tiles, t => Assert.Null(t.Validate())); // her kare Overpass sınırının içinde
        Assert.Equal(7 * 20, tiles.Count); // 6,4° enlem → 7 sıra, 19,3° boylam → 20 sütun
        Assert.Equal(new BoundingBox(35.8, 25.6, 36.8, 26.6), tiles[0]);
        Assert.Equal(new BoundingBox(41.8, 44.6, 42.2, 44.9), tiles[^1]); // son kare kalan kadar
        var area = tiles.Sum(t => (t.North - t.South) * (t.East - t.West));
        Assert.Equal(6.4 * 19.3, area, 6);
    }
}
