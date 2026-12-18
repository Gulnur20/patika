using Patika.Application.Abstractions;

namespace Patika.Application.Weather;

/// <summary>Şu anki hava. Sıcaklık °C, rüzgâr km/sa. Kod: WMO hava kodu (0 açık, 61 yağmur, 95 fırtına...).</summary>
public sealed record CurrentWeather(DateTimeOffset Time, double TemperatureC, int WeatherCode, double? WindKmh);

/// <summary>Bir günün tahmini. Gün doğumu/batımı yerel saatiyle (DateTimeOffset, ör. +03:00).</summary>
public sealed record DailyWeather(
    DateOnly Date,
    int? WeatherCode,
    double? MaxC,
    double? MinC,
    int? PrecipitationProbability, // %
    double? WindMaxKmh,
    DateTimeOffset? Sunrise,
    DateTimeOffset? Sunset);

/// <summary>Rotanın başlangıç noktasındaki hava: şimdi ve bugünden itibaren birkaç gün.</summary>
public sealed record WeatherForecast(CurrentWeather? Current, IReadOnlyList<DailyWeather> Days, string TimeZone);

/// <summary>Hava durumu kaynağı (Infrastructure'da Open-Meteo). Ulaşılamazsa null.</summary>
public interface IWeatherProvider
{
    Task<WeatherForecast?> GetForecastAsync(double latitude, double longitude, CancellationToken ct = default);
}

/// <summary>Sonuç: rota bulunamadıysa TrailFound=false; bulundu ama hava alınamadıysa Forecast=null.</summary>
public sealed record TrailWeatherResult(bool TrailFound, WeatherForecast? Forecast);

public interface ITrailWeatherService
{
    Task<TrailWeatherResult> GetForTrailAsync(Guid trailId, CancellationToken ct = default);
}

public sealed class TrailWeatherService(ITrailRepository trails, IWeatherProvider weather, ICurrentUser currentUser)
    : ITrailWeatherService
{
    public async Task<TrailWeatherResult> GetForTrailAsync(Guid trailId, CancellationToken ct = default)
    {
        // Gizli rotanın başlangıç noktası (ör. evinin önü) başkasına sızmasın: rota gibi aynı görme kuralı.
        var start = await trails.GetStartAsync(trailId, ct);
        if (start is null || (!start.Access.IsPublic && start.Access.OwnerId != currentUser.UserId))
            return new TrailWeatherResult(false, null);

        return new TrailWeatherResult(true, await weather.GetForecastAsync(start.Latitude, start.Longitude, ct));
    }
}
