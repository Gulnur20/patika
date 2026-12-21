using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Patika.Application.Conditions;
using Patika.Application.Trails;
using Patika.Domain.Entities;
using Patika.Infrastructure.Persistence;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class ConditionTests(PatikaApiFactory api)
{
    // Rota 37.2153 → 37.2253 enleminde, 28.3636 boylamında kuzeye ~1,1 km.
    private static CreateTrailRequest Trail(bool isPublic) =>
        new("Durumlu rota", null, null, isPublic,
        [
            new TrackPointDto(37.2153, 28.3636, 10, DateTimeOffset.UtcNow.AddMinutes(-10)),
            new TrackPointDto(37.2253, 28.3636, 30, DateTimeOffset.UtcNow),
        ]);

    private static async Task<Guid> CreateTrailAsync(HttpClient client, bool isPublic = true) =>
        (await (await client.PostAsJsonAsync("/api/trails", Trail(isPublic), PatikaApiFactory.Json))
            .Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!.Id;

    private static Task<HttpResponseMessage> ReportAsync(HttpClient client, Guid trailId, TrailConditionType type,
        string? note = null, double? lat = null, double? lon = null) =>
        client.PostAsJsonAsync($"/api/trails/{trailId}/conditions", new ReportConditionRequest(type, note, lat, lon),
            PatikaApiFactory.Json);

    private static async Task<List<TrailConditionResponse>> ListAsync(HttpClient client, Guid trailId) =>
        (await client.GetFromJsonAsync<List<TrailConditionResponse>>($"/api/trails/{trailId}/conditions", PatikaApiFactory.Json))!;

    [Fact]
    public async Task Report_ThenEveryoneSeesIt_WithLocationAndExpiry()
    {
        var (owner, _) = await api.CreateUserClientAsync("durumsahip");
        var (walker, walkerAuth) = await api.CreateUserClientAsync("durumyuruyen");
        var trailId = await CreateTrailAsync(owner);

        var res = await ReportAsync(walker, trailId, TrailConditionType.FallenTree, "  Köprüden sonra ağaç var  ", 37.2200, 28.3640);
        res.EnsureSuccessStatusCode();
        var saved = (await res.Content.ReadFromJsonAsync<TrailConditionResponse>(PatikaApiFactory.Json))!;

        Assert.Equal("Köprüden sonra ağaç var", saved.Note);
        Assert.Equal(walkerAuth.User.UserName, saved.UserName);
        Assert.Equal(37.2200, saved.Latitude!.Value, 4);
        Assert.Equal(28.3640, saved.Longitude!.Value, 4);
        Assert.True(saved.CanDelete);
        Assert.InRange((saved.ExpiresAt - saved.CreatedAt).TotalDays, 29.9, 30.1);

        var anonymous = Assert.Single(await ListAsync(api.CreateClient(), trailId));
        Assert.Equal(TrailConditionType.FallenTree, anonymous.Type);
        Assert.False(anonymous.CanDelete);
        Assert.True(Assert.Single(await ListAsync(owner, trailId)).CanDelete); // rota sahibi silebilir
    }

    [Fact]
    public async Task ReportingSameTypeAgain_RefreshesInsteadOfDuplicating()
    {
        var (owner, _) = await api.CreateUserClientAsync("durumtekrar");
        var trailId = await CreateTrailAsync(owner);

        var first = await (await ReportAsync(owner, trailId, TrailConditionType.Muddy, "Biraz çamur"))
            .Content.ReadFromJsonAsync<TrailConditionResponse>(PatikaApiFactory.Json);
        var second = await (await ReportAsync(owner, trailId, TrailConditionType.Muddy, "Çok çamurlu"))
            .Content.ReadFromJsonAsync<TrailConditionResponse>(PatikaApiFactory.Json);
        await ReportAsync(owner, trailId, TrailConditionType.SnowIce);

        var list = await ListAsync(owner, trailId);
        Assert.Equal(2, list.Count);
        Assert.Equal(first!.Id, second!.Id);
        Assert.Equal("Çok çamurlu", list.Single(c => c.Type == TrailConditionType.Muddy).Note);
        Assert.Equal(TrailConditionType.SnowIce, list[0].Type); // en yeni önce
    }

    [Fact]
    public async Task LocationFarFromTrail_IsRejected()
    {
        var (owner, _) = await api.CreateUserClientAsync("durumuzak");
        var trailId = await CreateTrailAsync(owner);

        var res = await ReportAsync(owner, trailId, TrailConditionType.Closed, null, 37.2200, 28.3700); // ~530 m doğuda

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("location", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Other_WithoutNote_IsRejected()
    {
        var (owner, _) = await api.CreateUserClientAsync("durumdiger");
        var trailId = await CreateTrailAsync(owner);

        var res = await ReportAsync(owner, trailId, TrailConditionType.Other, "   ");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("note", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ExpiredConditions_AreNotListed()
    {
        var (owner, _) = await api.CreateUserClientAsync("durumsure");
        var trailId = await CreateTrailAsync(owner);
        var saved = await (await ReportAsync(owner, trailId, TrailConditionType.Muddy))
            .Content.ReadFromJsonAsync<TrailConditionResponse>(PatikaApiFactory.Json);

        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PatikaDbContext>();
            await db.TrailConditions.Where(c => c.Id == saved!.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));
        }

        Assert.Empty(await ListAsync(owner, trailId));
    }

    [Fact]
    public async Task PrivateTrail_OnlyOwnerCanSeeAndReport()
    {
        var (owner, _) = await api.CreateUserClientAsync("durumgizli");
        var (stranger, _) = await api.CreateUserClientAsync("durumyabanci");
        var trailId = await CreateTrailAsync(owner, isPublic: false);

        Assert.Equal(HttpStatusCode.OK, (await ReportAsync(owner, trailId, TrailConditionType.Closed)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/trails/{trailId}/conditions")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ReportAsync(stranger, trailId, TrailConditionType.Muddy)).StatusCode);
    }

    [Fact]
    public async Task Delete_ByReporterOrTrailOwner_NotByOthers()
    {
        var (owner, _) = await api.CreateUserClientAsync("durumsil");
        var (reporter, _) = await api.CreateUserClientAsync("durumbildiren");
        var (other, _) = await api.CreateUserClientAsync("durumbaska");
        var trailId = await CreateTrailAsync(owner);

        var a = (await (await ReportAsync(reporter, trailId, TrailConditionType.Overgrown))
            .Content.ReadFromJsonAsync<TrailConditionResponse>(PatikaApiFactory.Json))!;
        var b = (await (await ReportAsync(reporter, trailId, TrailConditionType.NoWater))
            .Content.ReadFromJsonAsync<TrailConditionResponse>(PatikaApiFactory.Json))!;

        Assert.Equal(HttpStatusCode.Forbidden, (await other.DeleteAsync($"/api/conditions/{a.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().DeleteAsync($"/api/conditions/{a.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await reporter.DeleteAsync($"/api/conditions/{a.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/conditions/{b.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.DeleteAsync($"/api/conditions/{b.Id}")).StatusCode);
        Assert.Empty(await ListAsync(owner, trailId));
    }

    [Fact]
    public async Task DeletingTrail_DeletesItsConditions()
    {
        var (owner, _) = await api.CreateUserClientAsync("durumrotasil");
        var trailId = await CreateTrailAsync(owner);
        await ReportAsync(owner, trailId, TrailConditionType.Damaged);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/trails/{trailId}")).StatusCode);

        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PatikaDbContext>();
        Assert.False(await db.TrailConditions.AnyAsync(c => c.TrailId == trailId));
    }
}
