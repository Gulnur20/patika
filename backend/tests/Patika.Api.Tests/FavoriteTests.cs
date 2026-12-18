using System.Net;
using System.Net.Http.Json;
using Patika.Application.Trails;
using Patika.Domain.Enums;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class FavoriteTests(PatikaApiFactory api)
{
    private static CreateTrailRequest Trail(string title, bool isPublic = true) =>
        new(title, null, null, isPublic,
        [
            new TrackPointDto(37.2153, 28.3636, 10, DateTimeOffset.UtcNow.AddMinutes(-10)),
            new TrackPointDto(37.2253, 28.3636, 30, DateTimeOffset.UtcNow),
        ]);

    private static async Task<TrailDetailsResponse> CreateAsync(HttpClient client, string title, bool isPublic = true) =>
        (await (await client.PostAsJsonAsync("/api/trails", Trail(title, isPublic), PatikaApiFactory.Json))
            .Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!;

    private static async Task<List<string>> FavoriteTitlesAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<PagedResult<TrailSummaryResponse>>("/api/trails/favorites", PatikaApiFactory.Json))!
            .Items.Select(t => t.Title).ToList();

    private static async Task<TrailDetailsResponse> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<TrailDetailsResponse>($"/api/trails/{id}", PatikaApiFactory.Json))!;

    [Fact]
    public async Task AddListRemove_NewestFirst()
    {
        var (owner, _) = await api.CreateUserClientAsync("favsahip");
        var (me, _) = await api.CreateUserClientAsync("favben");
        var first = await CreateAsync(owner, "Birinci");
        var second = await CreateAsync(owner, "İkinci");

        Assert.Equal(HttpStatusCode.NoContent, (await me.PutAsync($"/api/trails/{first.Id}/favorite", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await me.PutAsync($"/api/trails/{second.Id}/favorite", null)).StatusCode);

        Assert.Equal(["İkinci", "Birinci"], await FavoriteTitlesAsync(me));
        Assert.True((await GetAsync(me, first.Id)).IsFavorite);
        Assert.False((await GetAsync(owner, first.Id)).IsFavorite); // başkasının favorisi bana yansımaz
        Assert.False((await GetAsync(api.CreateClient(), first.Id)).IsFavorite); // giriş yapmamış

        Assert.Equal(HttpStatusCode.NoContent, (await me.DeleteAsync($"/api/trails/{first.Id}/favorite")).StatusCode);
        Assert.Equal(["İkinci"], await FavoriteTitlesAsync(me));
        Assert.False((await GetAsync(me, first.Id)).IsFavorite);
    }

    [Fact]
    public async Task AddingOrRemovingTwice_IsNotAnError()
    {
        var (me, _) = await api.CreateUserClientAsync("favcift");
        var trail = await CreateAsync(me, "Kendi rotam"); // kendi rotası da favori olabilir

        // Aynı anda iki dokunuş: ikisi de başarılı, tek kayıt.
        var both = await Task.WhenAll(
            me.PutAsync($"/api/trails/{trail.Id}/favorite", null),
            me.PutAsync($"/api/trails/{trail.Id}/favorite", null));
        Assert.All(both, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        Assert.Equal(["Kendi rotam"], await FavoriteTitlesAsync(me));

        await me.DeleteAsync($"/api/trails/{trail.Id}/favorite");
        Assert.Equal(HttpStatusCode.NoContent, (await me.DeleteAsync($"/api/trails/{trail.Id}/favorite")).StatusCode);
    }

    [Fact]
    public async Task SomeoneElsesPrivateTrail_CannotBeAdded()
    {
        var (owner, _) = await api.CreateUserClientAsync("favgizli");
        var (me, _) = await api.CreateUserClientAsync("favmerak");
        var hidden = await CreateAsync(owner, "Gizli", isPublic: false);

        Assert.Equal(HttpStatusCode.NotFound, (await me.PutAsync($"/api/trails/{hidden.Id}/favorite", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await me.PutAsync($"/api/trails/{Guid.NewGuid()}/favorite", null)).StatusCode);
        Assert.Empty(await FavoriteTitlesAsync(me));
    }

    [Fact]
    public async Task TrailMadePrivateLater_DisappearsFromList_AndComesBack()
    {
        var (owner, _) = await api.CreateUserClientAsync("favsonra");
        var (me, _) = await api.CreateUserClientAsync("favtakip");
        var trail = await CreateAsync(owner, "Önce açık");
        await me.PutAsync($"/api/trails/{trail.Id}/favorite", null);

        await owner.PutAsJsonAsync($"/api/trails/{trail.Id}",
            new UpdateTrailRequest(trail.Title, null, Difficulty.Easy, IsPublic: false), PatikaApiFactory.Json);
        Assert.Empty(await FavoriteTitlesAsync(me));

        await owner.PutAsJsonAsync($"/api/trails/{trail.Id}",
            new UpdateTrailRequest(trail.Title, null, Difficulty.Easy, IsPublic: true), PatikaApiFactory.Json);
        Assert.Equal(["Önce açık"], await FavoriteTitlesAsync(me));
    }

    [Fact]
    public async Task DeletedTrail_LeavesTheList()
    {
        var (owner, _) = await api.CreateUserClientAsync("favsil");
        var (me, _) = await api.CreateUserClientAsync("favkayip");
        var trail = await CreateAsync(owner, "Silinecek");
        await me.PutAsync($"/api/trails/{trail.Id}/favorite", null);

        await owner.DeleteAsync($"/api/trails/{trail.Id}");

        Assert.Empty(await FavoriteTitlesAsync(me));
    }

    [Fact]
    public async Task WithoutLogin_Returns401()
    {
        var anonymous = api.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/trails/favorites")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsync($"/api/trails/{Guid.NewGuid()}/favorite", null)).StatusCode);
    }
}
