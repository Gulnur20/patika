using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Patika.Application.Trails;
using Patika.Domain.Enums;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class UpdateTrailTests(PatikaApiFactory api)
{
    private static CreateTrailRequest Trail(string title) =>
        new(title, "Eski açıklama", null, true,
        [
            new TrackPointDto(37.2153, 28.3636, 10, DateTimeOffset.UtcNow.AddMinutes(-10)),
            new TrackPointDto(37.2253, 28.3636, 30, DateTimeOffset.UtcNow),
        ]);

    private static async Task<TrailDetailsResponse> CreateAsync(HttpClient client, string title) =>
        (await (await client.PostAsJsonAsync("/api/trails", Trail(title), PatikaApiFactory.Json))
            .Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!;

    [Fact]
    public async Task Owner_CanRenameAndMakePrivate()
    {
        var (owner, _) = await api.CreateUserClientAsync("duzenle");
        var trail = await CreateAsync(owner, "İlk ad");

        var res = await owner.PutAsJsonAsync($"/api/trails/{trail.Id}",
            new UpdateTrailRequest("  Yeni ad  ", "   ", Difficulty.Hard, IsPublic: false), PatikaApiFactory.Json);
        var updated = await res.Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("Yeni ad", updated!.Title);       // boşluklar kırpıldı
        Assert.Null(updated.Description);              // sadece boşluksa açıklama silinir
        Assert.Equal(Difficulty.Hard, updated.Difficulty);
        Assert.False(updated.IsPublic);
        Assert.Equal(trail.DistanceMeters, updated.DistanceMeters); // çizgi ve ölçümler değişmez
        Assert.Equal(trail.CreatedAt, updated.CreatedAt);

        // Artık gizli: giriş yapmamış biri göremez.
        Assert.Equal(HttpStatusCode.NotFound, (await api.CreateClient().GetAsync($"/api/trails/{trail.Id}")).StatusCode);
    }

    [Fact]
    public async Task Stranger_CannotEdit_AndTrailStaysTheSame()
    {
        var (owner, _) = await api.CreateUserClientAsync("sahibi");
        var (stranger, _) = await api.CreateUserClientAsync("yabanci");
        var trail = await CreateAsync(owner, "Dokunma");

        var res = await stranger.PutAsJsonAsync($"/api/trails/{trail.Id}",
            new UpdateTrailRequest("Ele geçirildi", null, Difficulty.Easy, true), PatikaApiFactory.Json);

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        var after = await owner.GetFromJsonAsync<TrailDetailsResponse>($"/api/trails/{trail.Id}", PatikaApiFactory.Json);
        Assert.Equal("Dokunma", after!.Title);
    }

    [Fact]
    public async Task WithoutLogin_Returns401()
    {
        var res = await api.CreateClient().PutAsJsonAsync($"/api/trails/{Guid.NewGuid()}",
            new UpdateTrailRequest("Ad", null, Difficulty.Easy, true), PatikaApiFactory.Json);

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task EmptyTitleAndMissingDifficulty_Return400()
    {
        var (owner, _) = await api.CreateUserClientAsync("hatali");
        var trail = await CreateAsync(owner, "Geçerli");

        // Zorluk hiç gönderilmedi.
        var res = await owner.PutAsJsonAsync($"/api/trails/{trail.Id}", new { title = " ", isPublic = true });
        var problem = await res.Content.ReadFromJsonAsync<ValidationProblemDetails>(PatikaApiFactory.Json);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("title", problem!.Errors.Keys);
        Assert.Contains("difficulty", problem.Errors.Keys);
    }
}
