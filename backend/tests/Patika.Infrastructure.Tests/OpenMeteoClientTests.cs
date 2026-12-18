using System.Net;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Patika.Infrastructure.Weather;

namespace Patika.Infrastructure.Tests;

public class OpenMeteoClientTests
{
    // Open-Meteo'nun gerçek cevabından kısaltılmış örnek (18 Aralık 2026, Muğla). Yarın rüzgâr bilinmiyor (null).
    private const string Sample = """
        {"latitude":37.18998,"longitude":28.376467,"utc_offset_seconds":10800,"timezone":"Europe/Istanbul",
         "current":{"time":"2026-12-18T12:30","interval":900,"temperature_2m":12.1,"weather_code":0,"wind_speed_10m":3.8},
         "daily":{"time":["2026-12-18","2026-12-19"],"weather_code":[3,80],"temperature_2m_max":[14.4,11.1],
                  "temperature_2m_min":[4.7,5.7],"precipitation_probability_max":[0,18],"wind_speed_10m_max":[6.6,null],
                  "sunrise":["2026-12-18T08:14","2026-12-19T08:15"],"sunset":["2026-12-18T17:51","2026-12-19T17:51"]}}
        """;

    private sealed class FakeServer(HttpStatusCode status = HttpStatusCode.OK, string body = Sample) : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Urls.Add(request.RequestUri!.ToString());
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }

    private static OpenMeteoClient Client(FakeServer server, IMemoryCache? cache = null) =>
        new(new HttpClient(server), cache ?? new MemoryCache(new MemoryCacheOptions()), NullLogger<OpenMeteoClient>.Instance);

    [Fact]
    public async Task Parses_CurrentAndDaily_WithLocalOffset()
    {
        var forecast = (await Client(new FakeServer()).GetForecastAsync(37.2153, 28.3636))!;

        Assert.Equal("Europe/Istanbul", forecast.TimeZone);
        Assert.Equal(12.1, forecast.Current!.TemperatureC);
        Assert.Equal(0, forecast.Current.WeatherCode);

        Assert.Equal(2, forecast.Days.Count);
        var today = forecast.Days[0];
        Assert.Equal(new DateOnly(2026, 12, 18), today.Date);
        Assert.Equal((14.4, 4.7, 0), (today.MaxC!.Value, today.MinC!.Value, today.PrecipitationProbability!.Value));
        // Gün batımı yerel 17:51 (+03:00) = 14:51 UTC: telefon hangi saat dilimindeyse doğru anı bilir.
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 14, 51, 0, TimeSpan.Zero), today.Sunset!.Value.ToUniversalTime());
        Assert.Null(forecast.Days[1].WindMaxKmh); // bilinmeyen değer null kalır, 0 olmaz
    }

    [Fact]
    public async Task RoundsCoordinates_AndCachesNearbyRequests()
    {
        var server = new FakeServer();
        var client = Client(server);

        await client.GetForecastAsync(37.2153, 28.3636);
        await client.GetForecastAsync(37.2172, 28.3641); // ~200 m ötede: aynı ~1 km'lik kare

        var url = Assert.Single(server.Urls); // ikincisi önbellekten
        Assert.Contains("latitude=37.22&longitude=28.36", url); // Türkçe sistemde de nokta, virgül değil
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, Sample)]
    [InlineData(HttpStatusCode.OK, "bu json değil")]
    [InlineData(HttpStatusCode.OK, """{"error":true,"reason":"Latitude must be in range"}""")]
    public async Task Failure_ReturnsNull_AndIsNotCached(HttpStatusCode status, string body)
    {
        var cache = new MemoryCache(new MemoryCacheOptions());

        Assert.Null(await Client(new FakeServer(status, body), cache).GetForecastAsync(37.2, 28.3));
        Assert.NotNull(await Client(new FakeServer(), cache).GetForecastAsync(37.2, 28.3)); // sonra tekrar denenir
    }
}
