using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Patika.Application.Osm;

namespace Patika.Infrastructure.Osm;

/// <summary>appsettings.json'daki "Osm" bölümü.</summary>
public sealed class OsmOptions
{
    public const string SectionName = "Osm";

    /// <summary>Overpass sunucusu. Ana sunucu yoğunsa başka bir kamu sunucusu yazılabilir.</summary>
    public string OverpassUrl { get; set; } = "https://overpass-api.de/api/interpreter";

    /// <summary>Sunucu "meşgulüm" derse kaç kez daha denensin (her seferinde bekleme iki katına çıkar).</summary>
    public int MaxRetries { get; set; } = 4;

    public int FirstRetryDelaySeconds { get; set; } = 10;
}

/// <summary>OpenStreetMap verisini Overpass API'den çeker.</summary>
public sealed class OverpassClient(HttpClient http, IOptions<OsmOptions> options, ILogger<OverpassClient> log) : IOsmRouteSource
{
    private readonly OsmOptions _options = options.Value;

    // Overpass'in "yoğunum, sonra dene" anlamına gelen cevapları.
    private static readonly HashSet<HttpStatusCode> Busy =
        [HttpStatusCode.TooManyRequests, HttpStatusCode.BadGateway, HttpStatusCode.ServiceUnavailable, HttpStatusCode.GatewayTimeout];

    public async Task<IReadOnlyList<OsmRoute>> GetHikingRoutesAsync(BoundingBox area, string? countryCode = null, CancellationToken ct = default)
    {
        var query = OverpassJson.HikingRoutesQuery(area, countryCode);
        var delay = TimeSpan.FromSeconds(_options.FirstRetryDelaySeconds);

        for (var attempt = 0; ; attempt++)
        {
            using var content = new FormUrlEncodedContent([new("data", query)]);
            using var response = await http.PostAsync(_options.OverpassUrl, content, ct);

            if (response.IsSuccessStatusCode)
            {
                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                return await OverpassJson.ParseAsync(stream, ct);
            }

            if (!Busy.Contains(response.StatusCode) || attempt >= _options.MaxRetries)
                throw new HttpRequestException(
                    $"Overpass isteği başarısız: {(int)response.StatusCode} {response.ReasonPhrase}. " +
                    "Sunucu yoğun olabilir; biraz sonra tekrar dene ya da --file ile indirilmiş bir dosya kullan.",
                    null, response.StatusCode);

            // Kibar istemci: sunucu yoğunsa bekle, her seferinde iki katı bekle (üstel geri çekilme).
            log.LogWarning("Overpass yoğun ({Status}). {Seconds} sn sonra tekrar denenecek ({Attempt}/{Max})",
                (int)response.StatusCode, delay.TotalSeconds, attempt + 1, _options.MaxRetries);
            await Task.Delay(delay, ct);
            delay *= 2;
        }
    }
}
