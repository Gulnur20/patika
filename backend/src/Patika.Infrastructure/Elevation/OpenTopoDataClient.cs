using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;
using Patika.Application.Elevation;

namespace Patika.Infrastructure.Elevation;

/// <summary>appsettings.json'daki "Elevation" bölümü.</summary>
public sealed class ElevationOptions
{
    public const string SectionName = "Elevation";

    /// <summary>OpenTopoData'nın ücretsiz sunucusu, SRTM 30 m verisi (NASA uydu ölçümü, kamu malı).</summary>
    public string BaseUrl { get; set; } = "https://api.opentopodata.org/v1/srtm30m";

    /// <summary>Ücretsiz sunucu tek istekte en fazla 100 nokta kabul eder.</summary>
    public int BatchSize { get; set; } = 100;

    /// <summary>Ücretsiz sunucu saniyede 1 istek kabul eder; biraz pay bırakıyoruz.</summary>
    public int DelayBetweenRequestsMs { get; set; } = 1100;

    public int MaxRetries { get; set; } = 3;
    public int FirstRetryDelaySeconds { get; set; } = 5;
}

/// <summary>OpenTopoData API'sinden yükseklik çeker: GET {BaseUrl}?locations=lat,lon|lat,lon|...</summary>
public sealed class OpenTopoDataClient(HttpClient http, IOptions<ElevationOptions> options, ILogger<OpenTopoDataClient> log)
    : IElevationSource
{
    private readonly ElevationOptions _options = options.Value;
    private bool _firstRequest = true;

    public async Task<IReadOnlyList<double?>> GetElevationsAsync(IReadOnlyList<Coordinate> points, CancellationToken ct = default)
    {
        var result = new List<double?>(points.Count);
        foreach (var batch in points.Chunk(_options.BatchSize))
            result.AddRange(await GetBatchAsync(batch, ct));
        return result;
    }

    private async Task<IReadOnlyList<double?>> GetBatchAsync(Coordinate[] batch, CancellationToken ct)
    {
        // Kibar istemci: ücretsiz sunucunun hız sınırına uy (istekler arası bekle).
        if (!_firstRequest) await Task.Delay(_options.DelayBetweenRequestsMs, ct);
        _firstRequest = false;

        // Invariant: Türkçe Windows'ta 37.2 → "37,2" yazılır ve sunucu anlamaz.
        var locations = string.Join('|', batch.Select(c => string.Create(CultureInfo.InvariantCulture, $"{c.Y:0.######},{c.X:0.######}")));
        var url = $"{_options.BaseUrl}?locations={Uri.EscapeDataString(locations)}";
        var delay = TimeSpan.FromSeconds(_options.FirstRetryDelaySeconds);

        for (var attempt = 0; ; attempt++)
        {
            using var response = await http.GetAsync(url, ct);
            if (response.IsSuccessStatusCode)
            {
                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                var elevations = await ParseAsync(stream, ct);
                if (elevations.Count != batch.Length)
                    throw new FormatException($"Yükseklik servisi {batch.Length} nokta yerine {elevations.Count} değer döndü.");
                return elevations;
            }

            var retryable = response.StatusCode is HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500;
            if (!retryable || attempt >= _options.MaxRetries)
                throw new HttpRequestException(
                    $"Yükseklik servisi isteği başarısız: {(int)response.StatusCode} {response.ReasonPhrase}. " +
                    "Günlük sınır dolmuş olabilir; yarın kaldığı yerden devam eder.",
                    null, response.StatusCode);

            log.LogWarning("Yükseklik servisi yoğun ({Status}). {Seconds} sn sonra tekrar denenecek ({Attempt}/{Max})",
                (int)response.StatusCode, delay.TotalSeconds, attempt + 1, _options.MaxRetries);
            await Task.Delay(delay, ct);
            delay *= 2;
        }
    }

    /// <summary>{"results":[{"elevation":661.0,...},{"elevation":null,...}],"status":"OK"}</summary>
    public static async Task<IReadOnlyList<double?>> ParseAsync(Stream json, CancellationToken ct = default)
    {
        using var doc = await JsonDocument.ParseAsync(json, cancellationToken: ct);
        if (!doc.RootElement.TryGetProperty("results", out var results))
            throw new FormatException("Yükseklik servisi cevabında 'results' yok.");

        return results.EnumerateArray()
            .Select(r => r.TryGetProperty("elevation", out var e) && e.ValueKind == JsonValueKind.Number ? e.GetDouble() : (double?)null)
            .ToList();
    }
}
