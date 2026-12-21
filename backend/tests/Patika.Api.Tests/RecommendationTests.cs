using System.Net;
using System.Net.Http.Json;
using Patika.Application.Recommendations;
using Patika.Application.Reviews;
using Patika.Application.Trails;

namespace Patika.Api.Tests;

/// <summary>
/// Testler aynı veritabanını paylaşıyor; başka testlerin rotaları karışmasın diye her test kendi uzak
/// köşesinde (Norveç, Kanada…) çalışıyor ve küçük yarıçap kullanıyor.
/// </summary>
[Collection(ApiCollection.Name)]
public class RecommendationTests(PatikaApiFactory api)
{
    /// <summary>Başlangıçtan kuzeye km uzunluğunda düz rota (0,01° enlem ≈ 1,11 km).</summary>
    private static CreateTrailRequest Trail(string name, double lat, double lon, double km, bool isPublic = true)
    {
        var end = lat + km / 111.2;
        return new(name, null, null, isPublic,
        [
            new TrackPointDto(lat, lon, 10, DateTimeOffset.UtcNow.AddMinutes(-60)),
            new TrackPointDto((lat + end) / 2, lon, 20, DateTimeOffset.UtcNow.AddMinutes(-30)),
            new TrackPointDto(end, lon, 30, DateTimeOffset.UtcNow),
        ]);
    }

    private static async Task<Guid> CreateAsync(HttpClient client, CreateTrailRequest trail)
    {
        var res = await client.PostAsJsonAsync("/api/trails", trail, PatikaApiFactory.Json);
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!.Id;
    }

    private static async Task<RecommendationsResponse> RecommendAsync(HttpClient client, string query)
    {
        var res = await client.GetAsync($"/api/trails/recommended?{query}");
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<RecommendationsResponse>(PatikaApiFactory.Json))!;
    }

    [Fact]
    public async Task Personalized_PicksSimilarLength_SkipsOwnAndPrivateAndWalked()
    {
        const double lat = 60.10, lon = 10.50;
        var (me, _) = await api.CreateUserClientAsync("oneriyuruyen");
        var (other, _) = await api.CreateUserClientAsync("onerisahip");

        // Benim yürüyüşlerim ~5 km.
        await CreateAsync(me, Trail("Benim 1", lat, lon, 4.8));
        await CreateAsync(me, Trail("Benim 2", lat, lon + 0.01, 5.2));

        var fits = await CreateAsync(other, Trail("Uygun", lat + 0.02, lon, 5.8));
        await CreateAsync(other, Trail("Çok uzun", lat + 0.02, lon + 0.01, 30));
        await CreateAsync(other, Trail("Gizli", lat + 0.02, lon + 0.02, 5.5, isPublic: false));
        var walked = await CreateAsync(other, Trail("Yürüdüm", lat + 0.02, lon + 0.03, 5.6));
        (await me.PutAsJsonAsync($"/api/trails/{walked}/review", new SaveReviewRequest(4, null), PatikaApiFactory.Json))
            .EnsureSuccessStatusCode();

        var result = await RecommendAsync(me, FormattableString.Invariant($"lat={lat}&lon={lon}&radiusKm=10"));

        Assert.True(result.Personalized);
        Assert.InRange(result.TargetDistanceMeters!.Value, 5600, 5900); // ortanca 5 km'nin %15 fazlası
        var item = Assert.Single(result.Items);
        Assert.Equal(fits, item.Trail.Id);
        Assert.Contains(RecommendationReason.StepUp, item.Reasons);
    }

    [Fact]
    public async Task WithoutLocation_UsesLastWalkStart()
    {
        const double lat = 62.30, lon = 12.40;
        var (me, _) = await api.CreateUserClientAsync("onerikonumsuz");
        var (other, _) = await api.CreateUserClientAsync("onerikonumsuzsahip");
        await CreateAsync(me, Trail("Son yürüyüşüm", lat, lon, 3));
        var nearby = await CreateAsync(other, Trail("Yanı başında", lat + 0.005, lon, 3.2));

        var result = await RecommendAsync(me, "radiusKm=5");
        Assert.Equal([nearby], result.Items.Select(i => i.Trail.Id));
        Assert.Contains(RecommendationReason.Nearby, result.Items[0].Reasons);
    }

    [Fact]
    public async Task Anonymous_GetsNearbyWellRated_AndNothingWithoutLocation()
    {
        const double lat = 55.70, lon = -120.30;
        var (owner, _) = await api.CreateUserClientAsync("onerianonimsahip");
        var (fan1, _) = await api.CreateUserClientAsync("onerihayran1");
        var (fan2, _) = await api.CreateUserClientAsync("onerihayran2");
        var plain = await CreateAsync(owner, Trail("Sıradan", lat, lon, 4));
        var loved = await CreateAsync(owner, Trail("Sevilen", lat + 0.01, lon, 4));
        foreach (var fan in new[] { fan1, fan2 })
            (await fan.PutAsJsonAsync($"/api/trails/{loved}/review", new SaveReviewRequest(5, null), PatikaApiFactory.Json))
                .EnsureSuccessStatusCode();

        var anonymous = api.CreateClient();
        var result = await RecommendAsync(anonymous, FormattableString.Invariant($"lat={lat}&lon={lon}&radiusKm=10"));
        Assert.False(result.Personalized);
        Assert.Equal([loved, plain], result.Items.Select(i => i.Trail.Id));
        Assert.Equal((5.0, 2), (result.Items[0].AverageRating!.Value, result.Items[0].ReviewCount));
        Assert.Contains(RecommendationReason.HighlyRated, result.Items[0].Reasons);

        Assert.Empty((await RecommendAsync(anonymous, "")).Items); // nereye göre bilinmiyor
    }

    [Fact]
    public async Task BadQuery_IsRejected()
    {
        var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/trails/recommended?lat=37")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/trails/recommended?lat=37&lon=28&radiusKm=1000")).StatusCode);
    }
}
