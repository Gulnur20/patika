using System.Net;
using System.Net.Http.Json;
using Patika.Application.Lists;
using Patika.Application.Trails;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class ListTests(PatikaApiFactory api)
{
    private static CreateTrailRequest Trail(string name, bool isPublic) =>
        new(name, null, null, isPublic,
        [
            new TrackPointDto(37.2153, 28.3636, 10, DateTimeOffset.UtcNow.AddMinutes(-10)),
            new TrackPointDto(37.2253, 28.3636, 30, DateTimeOffset.UtcNow),
        ]);

    private static async Task<Guid> CreateTrailAsync(HttpClient client, string name = "Liste rotası", bool isPublic = true) =>
        (await (await client.PostAsJsonAsync("/api/trails", Trail(name, isPublic), PatikaApiFactory.Json))
            .Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!.Id;

    private static async Task<TrailListSummary> CreateListAsync(HttpClient client, string title, bool isPublic = true)
    {
        var res = await client.PostAsJsonAsync("/api/lists", new SaveTrailListRequest(title, null, isPublic), PatikaApiFactory.Json);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<TrailListSummary>(PatikaApiFactory.Json))!;
    }

    private static Task<HttpResponseMessage> AddAsync(HttpClient client, Guid listId, Guid trailId) =>
        client.PutAsync($"/api/lists/{listId}/trails/{trailId}", null);

    private static Task<TrailListDetails?> GetAsync(HttpClient client, Guid listId) =>
        client.GetFromJsonAsync<TrailListDetails>($"/api/lists/{listId}", PatikaApiFactory.Json);

    [Fact]
    public async Task CreateList_AddTrails_ThenOthersSeeIt()
    {
        var (owner, ownerAuth) = await api.CreateUserClientAsync("listesahip");
        var first = await CreateTrailAsync(owner, "Birinci");
        var second = await CreateTrailAsync(owner, "İkinci");

        var list = await CreateListAsync(owner, "  Yaz rotaları  ");
        Assert.Equal("Yaz rotaları", list.Title);
        Assert.Equal(ownerAuth.User.UserName, list.OwnerUserName);
        Assert.Equal(0, list.TrailCount);

        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(owner, list.Id, first)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(owner, list.Id, second)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(owner, list.Id, second)).StatusCode); // ikinci kez: tek kayıt

        var details = (await GetAsync(api.CreateClient(), list.Id))!;
        Assert.False(details.IsMine);
        Assert.Equal(2, details.List.TrailCount);
        Assert.Equal(["İkinci", "Birinci"], details.Trails.Select(t => t.Title)); // son eklenen önce
        Assert.True((await GetAsync(owner, list.Id))!.IsMine);
    }

    [Fact]
    public async Task Mine_WithTrailId_TellsWhichListsContainIt()
    {
        var (owner, _) = await api.CreateUserClientAsync("listeicinde");
        var trail = await CreateTrailAsync(owner);
        var withTrail = await CreateListAsync(owner, "İçinde var");
        var without = await CreateListAsync(owner, "İçinde yok", isPublic: false);
        await AddAsync(owner, withTrail.Id, trail);

        var mine = (await owner.GetFromJsonAsync<List<TrailListSummary>>($"/api/lists/mine?trailId={trail}", PatikaApiFactory.Json))!;
        Assert.True(mine.Single(l => l.Id == withTrail.Id).ContainsTrail);
        Assert.False(mine.Single(l => l.Id == without.Id).ContainsTrail);
        Assert.Equal(withTrail.Id, mine[0].Id); // rota eklenince liste en üste çıkar

        var plain = (await owner.GetFromJsonAsync<List<TrailListSummary>>("/api/lists/mine", PatikaApiFactory.Json))!;
        Assert.All(plain, l => Assert.Null(l.ContainsTrail));
    }

    [Fact]
    public async Task PrivateList_IsHiddenFromOthers_AndFromProfile()
    {
        var (owner, ownerAuth) = await api.CreateUserClientAsync("listegizli");
        var (other, _) = await api.CreateUserClientAsync("listebaska");
        var hidden = await CreateListAsync(owner, "Gizli liste", isPublic: false);
        var shown = await CreateListAsync(owner, "Açık liste");

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/lists/{hidden.Id}")).StatusCode);
        Assert.NotNull(await GetAsync(owner, hidden.Id));

        var profile = (await other.GetFromJsonAsync<List<TrailListSummary>>(
            $"/api/users/{ownerAuth.User.UserName}/lists", PatikaApiFactory.Json))!;
        Assert.Equal([shown.Id], profile.Select(l => l.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/users/boylebirikimseyok/lists")).StatusCode);
    }

    [Fact]
    public async Task PrivateTrails_AreNotCounted_OrShownToOthers()
    {
        var (owner, _) = await api.CreateUserClientAsync("listegizlirota");
        var (other, _) = await api.CreateUserClientAsync("listegizlibakan");
        var open = await CreateTrailAsync(owner, "Açık rota");
        var secret = await CreateTrailAsync(owner, "Gizli rota", isPublic: false);
        var list = await CreateListAsync(owner, "Karışık");
        await AddAsync(owner, list.Id, open);
        await AddAsync(owner, list.Id, secret);

        var seen = (await GetAsync(other, list.Id))!;
        Assert.Equal(1, seen.List.TrailCount);
        Assert.Equal([open], seen.Trails.Select(t => t.Id));
        Assert.Equal(2, (await GetAsync(owner, list.Id))!.List.TrailCount);
    }

    [Fact]
    public async Task OthersCannotChangeMyList_OrAddTheirPrivateTrail()
    {
        var (owner, _) = await api.CreateUserClientAsync("listekorunan");
        var (other, _) = await api.CreateUserClientAsync("listedegistiren");
        var list = await CreateListAsync(owner, "Benim");
        var mine = await CreateTrailAsync(owner);
        var theirSecret = await CreateTrailAsync(other, "Başkasının gizlisi", isPublic: false);

        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(other, list.Id, mine)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/api/lists/{list.Id}",
            new SaveTrailListRequest("Ele geçirildi", null, true), PatikaApiFactory.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/lists/{list.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(owner, list.Id, theirSecret)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(owner, list.Id, Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().PostAsJsonAsync("/api/lists",
            new SaveTrailListRequest("Anonim", null, true), PatikaApiFactory.Json)).StatusCode);
    }

    [Fact]
    public async Task Update_Remove_AndDelete()
    {
        var (owner, _) = await api.CreateUserClientAsync("listeduzenle");
        var trail = await CreateTrailAsync(owner);
        var list = await CreateListAsync(owner, "Eski ad");
        await AddAsync(owner, list.Id, trail);

        var res = await owner.PutAsJsonAsync($"/api/lists/{list.Id}",
            new SaveTrailListRequest("Yeni ad", "  Kısa açıklama ", false), PatikaApiFactory.Json);
        var updated = (await res.Content.ReadFromJsonAsync<TrailListSummary>(PatikaApiFactory.Json))!;
        Assert.Equal(("Yeni ad", "Kısa açıklama", false), (updated.Title, updated.Description, updated.IsPublic));

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/lists/{list.Id}/trails/{trail}")).StatusCode);
        Assert.Empty((await GetAsync(owner, list.Id))!.Trails);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/lists/{list.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/lists/{list.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/trails/{trail}")).StatusCode); // rota yerinde
    }

    [Fact]
    public async Task DeletingTrail_RemovesItFromLists()
    {
        var (owner, _) = await api.CreateUserClientAsync("listerotasil");
        var trail = await CreateTrailAsync(owner);
        var list = await CreateListAsync(owner, "Silinecek rotalı");
        await AddAsync(owner, list.Id, trail);

        (await owner.DeleteAsync($"/api/trails/{trail}")).EnsureSuccessStatusCode();
        Assert.Equal(0, (await GetAsync(owner, list.Id))!.List.TrailCount);
    }

    [Fact]
    public async Task EmptyOrLongTitle_IsRejected()
    {
        var (owner, _) = await api.CreateUserClientAsync("listeadsiz");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync("/api/lists",
            new SaveTrailListRequest("   ", null, true), PatikaApiFactory.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync("/api/lists",
            new SaveTrailListRequest(new string('a', TrailListRules.MaxTitleLength + 1), null, true), PatikaApiFactory.Json)).StatusCode);
    }
}
