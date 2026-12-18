using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Patika.Application.Weather;

namespace Patika.Infrastructure.Weather;

/// <summary>
/// Open-Meteo: ücretsiz, anahtarsız hava tahmini (ticari olmayan kullanım, CC BY 4.0: kaynak gösterilmeli).
/// https://open-meteo.com/en/docs
///
/// Aynı yere herkes aynı tahmini görür: koordinatı ~1 km'ye yuvarlayıp 30 dk saklıyoruz. Böylece
/// popüler bir rotanın kartını 100 kişi açsa da Open-Meteo'ya tek istek gider (ücretsiz sınır: günde 10.000).
/// </summary>
public sealed class OpenMeteoClient(HttpClient http, IMemoryCache cache, ILogger<OpenMeteoClient> log) : IWeatherProvider
{
    public const string BaseUrl = "https://api.open-meteo.com/v1/forecast";
    public static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(30);
    private const int ForecastDays = 3;

    public async Task<WeatherForecast?> GetForecastAsync(double latitude, double longitude, CancellationToken ct = default)
    {
        // 2 basamak ≈ 1,1 km: hava bu ölçekte değişmez, önbellek de daha çok işe yarar.
        var lat = Math.Round(latitude, 2);
        var lon = Math.Round(longitude, 2);
        var key = string.Create(CultureInfo.InvariantCulture, $"weather:{lat:0.00},{lon:0.00}");
        if (cache.TryGetValue(key, out WeatherForecast? cached)) return cached;

        var url = string.Create(CultureInfo.InvariantCulture,
                      $"{BaseUrl}?latitude={lat:0.00}&longitude={lon:0.00}&timezone=auto&forecast_days={ForecastDays}") +
                  "&current=temperature_2m,weather_code,wind_speed_10m" +
                  "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,wind_speed_10m_max,sunrise,sunset";
        try
        {
            using var response = await http.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
            {
                log.LogWarning("Open-Meteo {Status} döndü", (int)response.StatusCode);
                return null;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var forecast = Parse(json.RootElement);
            cache.Set(key, forecast, CacheFor);
            return forecast;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or FormatException
                                       or KeyNotFoundException or InvalidOperationException && !ct.IsCancellationRequested)
        {
            // Hava durumu süs: alınamazsa kart onsuz açılır, kullanıcıya hata göstermeye gerek yok.
            log.LogWarning(e, "Open-Meteo'dan hava durumu alınamadı");
            return null;
        }
    }

    /// <summary>
    /// timezone=auto: saatler rotanın yerel saatiyle, ama saat dilimi eki olmadan gelir ("2026-12-18T17:06").
    /// utc_offset_seconds ile DateTimeOffset'e çeviriyoruz ki telefon hangi dilimde olursa olsun doğru ansın.
    /// </summary>
    public static WeatherForecast Parse(JsonElement root)
    {
        var offset = TimeSpan.FromSeconds(root.GetProperty("utc_offset_seconds").GetInt32());
        var timeZone = root.TryGetProperty("timezone", out var tz) ? tz.GetString() ?? "UTC" : "UTC";

        CurrentWeather? current = null;
        if (root.TryGetProperty("current", out var c) && Number(c, "temperature_2m") is { } temperature)
        {
            current = new CurrentWeather(
                LocalTime(c.GetProperty("time").GetString()!, offset),
                temperature,
                (int)(Number(c, "weather_code") ?? 0),
                Number(c, "wind_speed_10m"));
        }

        var days = new List<DailyWeather>();
        if (root.TryGetProperty("daily", out var d))
        {
            var dates = d.GetProperty("time");
            for (var i = 0; i < dates.GetArrayLength(); i++)
            {
                days.Add(new DailyWeather(
                    DateOnly.ParseExact(dates[i].GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    At(d, "weather_code", i) is { } code ? (int)code : null,
                    At(d, "temperature_2m_max", i),
                    At(d, "temperature_2m_min", i),
                    At(d, "precipitation_probability_max", i) is { } p ? (int)Math.Round(p) : null,
                    At(d, "wind_speed_10m_max", i),
                    TimeAt(d, "sunrise", i, offset),
                    TimeAt(d, "sunset", i, offset)));
            }
        }

        return new WeatherForecast(current, days, timeZone);
    }

    private static double? Number(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    /// <summary>Günlük diziler gün sayısı kadar; bir değer bilinmiyorsa null gelir.</summary>
    private static double? At(JsonElement daily, string name, int i) =>
        daily.TryGetProperty(name, out var array) && i < array.GetArrayLength() && array[i].ValueKind == JsonValueKind.Number
            ? array[i].GetDouble()
            : null;

    private static DateTimeOffset? TimeAt(JsonElement daily, string name, int i, TimeSpan offset) =>
        daily.TryGetProperty(name, out var array) && i < array.GetArrayLength() && array[i].GetString() is { } s
            ? LocalTime(s, offset)
            : null;

    private static DateTimeOffset LocalTime(string value, TimeSpan offset) =>
        new(DateTime.ParseExact(value, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture), offset);
}
