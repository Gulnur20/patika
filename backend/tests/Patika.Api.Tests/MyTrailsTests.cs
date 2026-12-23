using System.Net;
using System.Net.Http.Json;
using Patika.Application.Trails;

namespace Patika.Api.Tests;

/// <summary>"Geçmiş" ekranının kullandığı uçlar: istatistikler ve silme.</summary>
[Collection(ApiCollection.Name)]
public class MyTrailsTests(PatikaApiFactory api)
{
    // İki nokta arası 0,01 derece enlem ≈ 1112 m, 10 dakika, 20 m tırmanış.
    private static CreateTrailRequest Trail(string title, bool isPublic = true, double latStep = 0.01) =>
        new(title, null, null, isPublic,
        [
            new TrackPointDto(37.2153, 28.3636, 10, DateTimeOffset.UtcNow.AddMinutes(-10)),
            new TrackPointDto(37.2153 + latStep, 28.3636, 30, DateTimeOffset.UtcNow),
        ]);

    private static async Task<TrailDetailsResponse> CreateAsync(HttpClient client, CreateTrailRequest request)
    {
        var res = await client.PostAsJsonAsync("/api/trails", request, PatikaApiFactory.Json);
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!;
    }

    [Fact]
    public async Task Stats_CountOnlyMyTrails_IncludingPrivate_AndPickLongest()
    {
        var (me, _) = await api.CreateUserClientAsync("istatistik");
        var (other, _) = await api.CreateUserClientAsync("baskasi");
        await CreateAsync(me, Trail("Kısa"));
        var longest = await CreateAsync(me, Trail("Uzun gizli", isPublic: false, latStep: 0.03));
        await CreateAsync(other, Trail("Başkasının"));

        var stats = await me.GetFromJsonAsync<TrailStatsResponse>(
            "/api/trails/mine/stats?tz=Europe/Istanbul", PatikaApiFactory.Json);

        Assert.Equal(2, stats!.AllTime.TrailCount);
        Assert.InRange(stats.AllTime.DistanceMeters, 4400, 4500); // ≈ 1112 + 3336
        Assert.Equal(40, stats.AllTime.ElevationGainMeters);
        Assert.Equal(1200, stats.AllTime.DurationSeconds);
        Assert.Equal(stats.AllTime, stats.ThisMonth); // ikisi de bu ay kaydedildi
        Assert.Equal(6, stats.LastMonths.Count);
        Assert.Equal(2, stats.LastMonths[^1].TrailCount);
        Assert.Equal(longest.Id, stats.Longest!.Id);
        Assert.Equal("Europe/Istanbul", stats.TimeZone);
    }

    [Fact]
    public async Task Stats_NewUser_AllZeros()
    {
        var (me, _) = await api.CreateUserClientAsync("yeni");

        var stats = await me.GetFromJsonAsync<TrailStatsResponse>("/api/trails/mine/stats", PatikaApiFactory.Json);

        Assert.Equal(PeriodStats.Empty, stats!.AllTime);
        Assert.Null(stats.Longest);
        Assert.Equal("UTC", stats.TimeZone);
    }

    [Fact]
    public async Task Stats_UnknownTimeZone_Returns400_WithoutLogin_Returns401()
    {
        var (me, _) = await api.CreateUserClientAsync("saat");

        Assert.Equal(HttpStatusCode.BadRequest, (await me.GetAsync("/api/trails/mine/stats?tz=Mars/Olympus")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/trails/mine/stats")).StatusCode);
    }

    [Fact]
    public async Task Year_SumsThisYearsWalks_AndPicksLongestAndHighest()
    {
        var (me, _) = await api.CreateUserClientAsync("yillik");
        var (other, _) = await api.CreateUserClientAsync("yillikbaska");
        await CreateAsync(me, Trail("Kısa"));
        var longest = await CreateAsync(me, Trail("Uzun", isPublic: false, latStep: 0.03));
        await CreateAsync(other, Trail("Başkasının"));

        var review = await me.GetFromJsonAsync<YearReviewResponse>("/api/trails/mine/year?tz=UTC", PatikaApiFactory.Json);

        Assert.Equal(DateTime.UtcNow.Year, review!.Year);
        Assert.Equal(2, review.Totals.TrailCount);
        Assert.Equal(1, review.ActiveDays);
        Assert.Equal(1, review.LongestStreakDays);
        Assert.Equal(DateTime.UtcNow.Month, review.BusiestMonth);
        Assert.Equal(longest.Id, review.Longest!.Id);
        Assert.NotNull(review.HighestClimb);
        Assert.Equal(PeriodStats.Empty, review.PreviousYear);
    }

    [Fact]
    public async Task Year_FutureYearOrBadTimeZone_Returns400_WithoutLogin_Returns401()
    {
        var (me, _) = await api.CreateUserClientAsync("yilhata");
        var next = DateTime.UtcNow.Year + 1;

        Assert.Equal(HttpStatusCode.BadRequest, (await me.GetAsync($"/api/trails/mine/year?year={next}&tz=UTC")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await me.GetAsync("/api/trails/mine/year?year=1999")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await me.GetAsync("/api/trails/mine/year?tz=Mars/Olympus")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/trails/mine/year")).StatusCode);
    }

    [Fact]
    public async Task MineList_IncludesRealDuration()
    {
        var (me, _) = await api.CreateUserClientAsync("sure");
        await CreateAsync(me, Trail("Süreli"));

        var mine = await me.GetFromJsonAsync<PagedResult<TrailSummaryResponse>>("/api/trails/mine", PatikaApiFactory.Json);

        Assert.Equal(600, Assert.Single(mine!.Items).DurationSeconds);
    }

    [Fact]
    public async Task Delete_OwnTrail_Returns204_AndItIsGone()
    {
        var (me, _) = await api.CreateUserClientAsync("silen");
        var trail = await CreateAsync(me, Trail("Silinecek"));

        Assert.Equal(HttpStatusCode.NoContent, (await me.DeleteAsync($"/api/trails/{trail.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await me.GetAsync($"/api/trails/{trail.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await me.DeleteAsync($"/api/trails/{trail.Id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_SomeoneElsesTrail_Returns404_AndTrailStays()
    {
        var (owner, _) = await api.CreateUserClientAsync("sahibi");
        var (stranger, _) = await api.CreateUserClientAsync("yabanci");
        var trail = await CreateAsync(owner, Trail("Dokunma"));

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/api/trails/{trail.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().DeleteAsync($"/api/trails/{trail.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/trails/{trail.Id}")).StatusCode);
    }

    [Fact]
    public async Task Heatmap_HasAllMyWalks_IncludingPrivate_AndNobodyElses()
    {
        var (me, _) = await api.CreateUserClientAsync("isiharita");
        var (other, _) = await api.CreateUserClientAsync("isibaska");
        await CreateAsync(me, Trail("Açık"));
        await CreateAsync(me, Trail("Gizli", isPublic: false, latStep: 0.03));
        await CreateAsync(other, Trail("Başkasının"));

        var map = await me.GetFromJsonAsync<TrailHeatmapResponse>("/api/trails/mine/heatmap", PatikaApiFactory.Json);

        Assert.Equal(2, map!.WalkCount);
        Assert.Equal(2, map.Lines.Count);
        Assert.InRange(map.TotalDistanceMeters, 4400, 4500);
        Assert.Equal([37.2153, 28.3636], map.Lines[0][0]);
        Assert.Equal([37.2153, 28.3636, 37.2453, 28.3636], map.Bounds!);
    }

    [Fact]
    public async Task Heatmap_IsEmptyWithoutWalks_AndNeedsSignIn()
    {
        var (me, _) = await api.CreateUserClientAsync("isibos");

        var map = await me.GetFromJsonAsync<TrailHeatmapResponse>("/api/trails/mine/heatmap", PatikaApiFactory.Json);

        Assert.Equal(0, map!.WalkCount);
        Assert.Null(map.Bounds);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/trails/mine/heatmap")).StatusCode);
    }
}
