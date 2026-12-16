using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;
using Patika.Infrastructure.Elevation;

namespace Patika.Infrastructure.Tests;

public class OpenTopoDataClientTests
{
    /// <summary>
    /// Sahte yükseklik sunucusu: her istekteki nokta sayısı kadar sonuç döndürür (yükseklik = sıra no).
    /// Önce "busy" sayısı kadar 429 verir.
    /// </summary>
    private sealed class FakeServer(int busy = 0, HttpStatusCode? failWith = null) : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.ToString();
            Urls.Add(url);
            if (failWith is { } status) return Task.FromResult(new HttpResponseMessage(status));
            if (busy-- > 0) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests));

            var locations = Uri.UnescapeDataString(request.RequestUri.Query).Split("locations=")[1].Split('|');
            var results = string.Join(',', locations.Select((_, i) =>
                i == 0 ? """{ "elevation": null }""" : $$"""{ "elevation": {{i}}.5, "location": {} }"""));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($$"""{ "results": [{{results}}], "status": "OK" }""", Encoding.UTF8, "application/json")
            });
        }
    }

    private static OpenTopoDataClient Client(FakeServer server, int batchSize = 100) =>
        new(new HttpClient(server),
            Options.Create(new ElevationOptions
            {
                BaseUrl = "https://example.test/v1/srtm30m",
                BatchSize = batchSize,
                DelayBetweenRequestsMs = 0,
                MaxRetries = 2,
                FirstRetryDelaySeconds = 0
            }),
            NullLogger<OpenTopoDataClient>.Instance);

    private static List<Coordinate> Points(int count) =>
        Enumerable.Range(0, count).Select(i => new Coordinate(28.3636, 37.2153 + i * 0.001)).ToList();

    [Fact]
    public async Task SplitsIntoBatches_AndKeepsOrder()
    {
        var server = new FakeServer();

        var elevations = await Client(server, batchSize: 100).GetElevationsAsync(Points(250));

        Assert.Equal(3, server.Urls.Count); // 100 + 100 + 50
        Assert.Equal(250, elevations.Count);
        Assert.Null(elevations[0]);         // servis null dönebilir (ör. deniz)
        Assert.Equal(1.5, elevations[1]);
        Assert.Null(elevations[100]);       // ikinci paketin ilki
        Assert.Equal(49.5, elevations[249]);
    }

    [Fact]
    public async Task Query_IsLatLon_WithDotDecimals()
    {
        var server = new FakeServer();

        await Client(server).GetElevationsAsync([new Coordinate(28.3636, 37.2153), new Coordinate(27.457, 37.036)]);

        // Türkçe sistemde de virgül değil nokta; önce enlem sonra boylam.
        Assert.Equal("locations=37.2153,28.3636|37.036,27.457",
            Uri.UnescapeDataString(new Uri(server.Urls[0]).Query.TrimStart('?')));
        Assert.StartsWith("https://example.test/v1/srtm30m?", server.Urls[0]);
    }

    [Fact]
    public async Task RateLimited_RetriesThenSucceeds()
    {
        var server = new FakeServer(busy: 2);

        var elevations = await Client(server).GetElevationsAsync(Points(3));

        Assert.Equal(3, server.Urls.Count);
        Assert.Equal(3, elevations.Count);
    }

    [Fact]
    public async Task BadRequest_IsNotRetried()
    {
        var server = new FakeServer(failWith: HttpStatusCode.BadRequest);

        await Assert.ThrowsAsync<HttpRequestException>(() => Client(server).GetElevationsAsync(Points(3)));
        Assert.Single(server.Urls);
    }

    [Fact]
    public async Task Parse_NoResults_Throws()
    {
        await Assert.ThrowsAsync<FormatException>(() =>
            OpenTopoDataClient.ParseAsync(new MemoryStream("""{ "status": "INVALID_REQUEST" }"""u8.ToArray())));
    }
}
