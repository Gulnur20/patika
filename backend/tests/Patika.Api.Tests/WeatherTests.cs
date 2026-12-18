using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Patika.Application.Trails;
using Patika.Application.Weather;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class WeatherTests(PatikaApiFactory api)
{
    /// <summary>Gerçek Open-Meteo yerine: istenen koordinatı kaydeder, "available" değilse null döner.</summary>
    private sealed class FakeWeather(bool available) : IWeatherProvider
    {
        public static (double Lat, double Lon)? LastAsked;

        public Task<WeatherForecast?> GetForecastAsync(double latitude, double longitude, CancellationToken ct = default)
        {
            LastAsked = (latitude, longitude);
            return Task.FromResult<WeatherForecast?>(available
                ? new WeatherForecast(new CurrentWeather(DateTimeOffset.UtcNow, 12.5, 0, 4), [], "Europe/Istanbul")
                : null);
        }
    }

    private async Task<(HttpClient Owner, HttpClient Other, HttpClient Anonymous)> ClientsAsync(bool available)
    {
        var app = api.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IWeatherProvider>(new FakeWeather(available))));
        var (owner, _) = await api.CreateUserClientAsync("hava");
        var (other, _) = await api.CreateUserClientAsync("havabaska");
        return (WithToken(app.CreateClient(), owner), WithToken(app.CreateClient(), other), app.CreateClient());
    }

    private static HttpClient WithToken(HttpClient client, HttpClient from)
    {
        client.DefaultRequestHeaders.Authorization = from.DefaultRequestHeaders.Authorization;
        return client;
    }

    private static async Task<TrailDetailsResponse> CreateAsync(HttpClient client, bool isPublic) =>
        (await (await client.PostAsJsonAsync("/api/trails", new CreateTrailRequest("Hava rotası", null, null, isPublic,
        [
            new TrackPointDto(37.2153, 28.3636, 10, DateTimeOffset.UtcNow.AddMinutes(-10)),
            new TrackPointDto(37.2253, 28.3636, 30, DateTimeOffset.UtcNow),
        ]), PatikaApiFactory.Json)).Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!;

    [Fact]
    public async Task PublicTrail_WeatherAtItsStart_ForAnyone()
    {
        var (owner, _, anonymous) = await ClientsAsync(available: true);
        var trail = await CreateAsync(owner, isPublic: true);

        var res = await anonymous.GetAsync($"/api/trails/{trail.Id}/weather");
        var forecast = await res.Content.ReadFromJsonAsync<WeatherForecast>(PatikaApiFactory.Json);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(12.5, forecast!.Current!.TemperatureC);
        Assert.Equal((37.2153, 28.3636), FakeWeather.LastAsked);
        Assert.True(res.Headers.CacheControl!.Private);
    }

    [Fact]
    public async Task PrivateTrail_OnlyOwnerGetsWeather()
    {
        var (owner, other, _) = await ClientsAsync(available: true);
        var trail = await CreateAsync(owner, isPublic: false);

        // Başlangıç noktası (belki evinin önü) hava isteğiyle bile sızmasın.
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/trails/{trail.Id}/weather")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/trails/{trail.Id}/weather")).StatusCode);
    }

    [Fact]
    public async Task WeatherServiceDown_Returns503()
    {
        var (owner, _, _) = await ClientsAsync(available: false);
        var trail = await CreateAsync(owner, isPublic: true);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await owner.GetAsync($"/api/trails/{trail.Id}/weather")).StatusCode);
    }
}
