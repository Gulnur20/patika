using System.Net;
using System.Net.Http.Json;
using Patika.Application.Trails;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class TrailAccessTests(PatikaApiFactory api)
{
    private static CreateTrailRequest Trail(string title, bool isPublic, double lat = 37.2153, double lon = 28.3636) =>
        new(title, null, null, isPublic,
        [
            new TrackPointDto(lat, lon, 10, DateTimeOffset.UtcNow.AddMinutes(-10)),
            new TrackPointDto(lat + 0.01, lon, 30, DateTimeOffset.UtcNow),
        ]);

    [Fact]
    public async Task CreateTrail_WithoutLogin_Returns401()
    {
        var res = await api.CreateClient().PostAsJsonAsync("/api/trails", Trail("Girişsiz", true), PatikaApiFactory.Json);

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task CreateTrail_WithLogin_IsOwnedByThatUser()
    {
        var (client, auth) = await api.CreateUserClientAsync("sahip");

        var res = await client.PostAsJsonAsync("/api/trails", Trail("Benim rotam", true), PatikaApiFactory.Json);
        var trail = await res.Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json);

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        Assert.Equal(auth.User.UserName, trail!.OwnerUserName);
        Assert.InRange(trail.DistanceMeters, 1100, 1125); // 0,01 derece enlem ≈ 1112 m
    }

    [Fact]
    public async Task PrivateTrail_IsVisibleOnlyToItsOwner()
    {
        var (owner, _) = await api.CreateUserClientAsync("gizli");
        var (stranger, _) = await api.CreateUserClientAsync("yabanci");
        var anonymous = api.CreateClient();

        var created = await (await owner.PostAsJsonAsync("/api/trails", Trail("Gizli rota", false), PatikaApiFactory.Json))
            .Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json);
        var url = $"/api/trails/{created!.Id}";

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(url + "/path")).StatusCode);
    }

    [Fact]
    public async Task Mine_ReturnsOnlyMyTrails_IncludingPrivateOnes()
    {
        var (me, _) = await api.CreateUserClientAsync("ben");
        var (other, _) = await api.CreateUserClientAsync("diger");
        await me.PostAsJsonAsync("/api/trails", Trail("Açık", true), PatikaApiFactory.Json);
        await me.PostAsJsonAsync("/api/trails", Trail("Gizli", false), PatikaApiFactory.Json);
        await other.PostAsJsonAsync("/api/trails", Trail("Başkasının", true), PatikaApiFactory.Json);

        var mine = await me.GetFromJsonAsync<PagedResult<TrailSummaryResponse>>("/api/trails/mine", PatikaApiFactory.Json);

        Assert.Equal(2, mine!.TotalCount);
        Assert.Equal(["Açık", "Gizli"], mine.Items.Select(t => t.Title).Order());
    }

    [Fact]
    public async Task Nearby_WorksWithoutLogin_AndHidesPrivateTrails()
    {
        // Diğer testlerden uzak, kendine ait bir bölge: Karadeniz kıyısı.
        var (owner, _) = await api.CreateUserClientAsync("karadeniz");
        await owner.PostAsJsonAsync("/api/trails", Trail("Açık sahil", true, 41.0, 39.7), PatikaApiFactory.Json);
        await owner.PostAsJsonAsync("/api/trails", Trail("Gizli sahil", false, 41.0, 39.7), PatikaApiFactory.Json);

        var nearby = await api.CreateClient().GetFromJsonAsync<PagedResult<TrailSummaryResponse>>(
            "/api/trails/nearby?lat=41.0&lon=39.7&radiusKm=5", PatikaApiFactory.Json);

        var only = Assert.Single(nearby!.Items);
        Assert.Equal("Açık sahil", only.Title);
    }

    [Fact]
    public async Task Mine_WithoutLogin_Returns401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/trails/mine")).StatusCode);
    }
}
