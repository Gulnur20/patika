using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Patika.Application.Photos;
using Patika.Application.Trails;
using SkiaSharp;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class PhotoTests(PatikaApiFactory api)
{
    // Kuzeye ~1,1 km'lik rota. Ortası (37.2203, 28.3636) rotanın üstünde.
    private static CreateTrailRequest Trail(bool isPublic) =>
        new("Fotoğraflı rota", null, null, isPublic,
        [
            new TrackPointDto(37.2153, 28.3636, 10, DateTimeOffset.UtcNow.AddMinutes(-20)),
            new TrackPointDto(37.2253, 28.3636, 30, DateTimeOffset.UtcNow),
        ]);

    private static async Task<TrailDetailsResponse> CreateTrailAsync(HttpClient client, bool isPublic = true) =>
        (await (await client.PostAsJsonAsync("/api/trails", Trail(isPublic), PatikaApiFactory.Json))
            .Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!;

    private static byte[] Jpeg(int width = 800, int height = 600)
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        surface.Canvas.Clear(SKColors.ForestGreen);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        return data.ToArray();
    }

    private static Task<HttpResponseMessage> Upload(HttpClient client, Guid trailId, byte[] file, string query = "")
    {
        var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(content, "photo", "IMG_0001.jpg");
        return client.PostAsync($"/api/trails/{trailId}/photos{query}", form);
    }

    private static async Task<TrailPhotoResponse> UploadOkAsync(HttpClient client, Guid trailId, string query = "")
    {
        var res = await Upload(client, trailId, Jpeg(), query);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<TrailPhotoResponse>(PatikaApiFactory.Json))!;
    }

    private static Task<List<TrailPhotoResponse>?> ListAsync(HttpClient client, Guid trailId) =>
        client.GetFromJsonAsync<List<TrailPhotoResponse>>($"/api/trails/{trailId}/photos", PatikaApiFactory.Json);

    [Fact]
    public async Task Upload_StoresPhotoWithLocation_AndAnyoneCanSeeItOnPublicTrail()
    {
        var (owner, _) = await api.CreateUserClientAsync("foto");
        var trail = await CreateTrailAsync(owner);

        var photo = await UploadOkAsync(owner, trail.Id, "?lat=37.2203&lon=28.3637&takenAt=2026-07-20T08:15:00%2B03:00");

        Assert.Equal(37.2203, photo.Latitude!.Value, 6);
        Assert.Equal(28.3637, photo.Longitude!.Value, 6);
        Assert.Equal(new DateTime(2026, 7, 20, 5, 15, 0, DateTimeKind.Utc), photo.TakenAt!.Value.ToUniversalTime());
        Assert.Equal((800, 600), (photo.Width, photo.Height));

        // Giriş yapmamış biri de görür: rota herkese açık.
        var anonymous = api.CreateClient();
        Assert.Equal(photo.Id, Assert.Single((await ListAsync(anonymous, trail.Id))!).Id);

        var thumb = await anonymous.GetAsync(photo.ThumbnailUrl);
        Assert.Equal(HttpStatusCode.OK, thumb.StatusCode);
        Assert.Equal("image/jpeg", thumb.Content.Headers.ContentType!.MediaType);
        using var thumbImage = SKBitmap.Decode(await thumb.Content.ReadAsByteArrayAsync());
        Assert.Equal((400, 300), (thumbImage.Width, thumbImage.Height));

        var full = await anonymous.GetAsync(photo.ImageUrl);
        Assert.Equal(HttpStatusCode.OK, full.StatusCode);
        Assert.True(full.Headers.CacheControl!.Private);
    }

    [Fact]
    public async Task PhotoFarFromTrail_IsKeptWithoutLocation()
    {
        var (owner, _) = await api.CreateUserClientAsync("fotouzak");
        var trail = await CreateTrailAsync(owner);

        // İstanbul'da çekilmiş: Muğla'daki rotanın haritasında gösterilmemeli.
        var photo = await UploadOkAsync(owner, trail.Id, "?lat=41.0082&lon=28.9784");

        Assert.Null(photo.Latitude);
        Assert.Null(photo.Longitude);
    }

    private static string TakenAt(DateTimeOffset t) => Uri.EscapeDataString(t.ToString("o"));

    [Fact]
    public async Task PhotoWithoutLocation_IsPlacedWhereWeWereAtThatMoment()
    {
        var (owner, _) = await api.CreateUserClientAsync("fotosaat");
        var now = DateTimeOffset.UtcNow;
        // Kuzeye yürüyüş, 5 dakikada bir nokta: 10 dk önce 37.2153, 5 dk önce 37.2203, şimdi 37.2253.
        var request = new CreateTrailRequest("Saatli rota", null, null, true,
        [
            new TrackPointDto(37.2153, 28.3636, 10, now.AddMinutes(-10)),
            new TrackPointDto(37.2203, 28.3636, 20, now.AddMinutes(-5)),
            new TrackPointDto(37.2253, 28.3636, 30, now),
        ]);
        var trail = (await (await owner.PostAsJsonAsync("/api/trails", request, PatikaApiFactory.Json))
            .Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!;

        // Android galeriden seçilen fotoğrafın konumunu gizliyor, sadece saati geliyor: 7,5 dk önce.
        var photo = await UploadOkAsync(owner, trail.Id, $"?takenAt={TakenAt(now.AddMinutes(-7.5))}");

        Assert.Equal(37.2178, photo.Latitude!.Value, 4);
        Assert.Equal(28.3636, photo.Longitude!.Value, 6);
    }

    [Fact]
    public async Task PhotoFarFromTrail_IsNotMovedOntoItByItsTime()
    {
        var (owner, _) = await api.CreateUserClientAsync("fotosaatuzak");
        var trail = await CreateTrailAsync(owner);

        // Saat yürüyüşe denk geliyor ama fotoğraf İstanbul'da çekilmiş: konum saatten önemli.
        var photo = await UploadOkAsync(owner, trail.Id,
            $"?lat=41.0082&lon=28.9784&takenAt={TakenAt(DateTimeOffset.UtcNow.AddMinutes(-10))}");

        Assert.Null(photo.Latitude);
    }

    [Fact]
    public async Task PhotoTakenOnAnotherDay_StaysWithoutLocation()
    {
        var (owner, _) = await api.CreateUserClientAsync("fotobaskagun");
        var trail = await CreateTrailAsync(owner);

        var photo = await UploadOkAsync(owner, trail.Id, $"?takenAt={TakenAt(DateTimeOffset.UtcNow.AddDays(-3))}");

        Assert.Null(photo.Latitude);
    }

    [Fact]
    public async Task PrivateTrailPhotos_AreHiddenFromOthers()
    {
        var (owner, _) = await api.CreateUserClientAsync("fotogizli");
        var (stranger, _) = await api.CreateUserClientAsync("fotobaska");
        var trail = await CreateTrailAsync(owner, isPublic: false);
        var photo = await UploadOkAsync(owner, trail.Id);

        Assert.Single((await ListAsync(owner, trail.Id))!);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(photo.ImageUrl)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/trails/{trail.Id}/photos")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(photo.ImageUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.CreateClient().GetAsync(photo.ThumbnailUrl)).StatusCode);
    }

    [Fact]
    public async Task OnlyOwner_CanUploadAndDelete()
    {
        var (owner, _) = await api.CreateUserClientAsync("fotosahip");
        var (stranger, _) = await api.CreateUserClientAsync("fotoyabanci");
        var trail = await CreateTrailAsync(owner);
        var photo = await UploadOkAsync(owner, trail.Id);

        Assert.Equal(HttpStatusCode.NotFound, (await Upload(stranger, trail.Id, Jpeg())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Upload(api.CreateClient(), trail.Id, Jpeg())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/api/photos/{photo.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/photos/{photo.Id}")).StatusCode);
        Assert.Empty((await ListAsync(owner, trail.Id))!);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(photo.ImageUrl)).StatusCode);
    }

    [Fact]
    public async Task DeletingTrail_DeletesItsPhotos()
    {
        var (owner, _) = await api.CreateUserClientAsync("fotorota");
        var trail = await CreateTrailAsync(owner);
        var photo = await UploadOkAsync(owner, trail.Id);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/trails/{trail.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(photo.ImageUrl)).StatusCode);
    }

    [Fact]
    public async Task NotAnImage_Returns400WithMessage()
    {
        var (owner, _) = await api.CreateUserClientAsync("fotobozuk");
        var trail = await CreateTrailAsync(owner);

        var res = await Upload(owner, trail.Id, "<html>sahte</html>"u8.ToArray());
        var problem = await res.Content.ReadFromJsonAsync<ValidationProblemDetails>(PatikaApiFactory.Json);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("JPEG", Assert.Single(problem!.Errors["photo"]));
    }

    [Fact]
    public async Task HalfALocation_Returns400()
    {
        var (owner, _) = await api.CreateUserClientAsync("fotoyarim");
        var trail = await CreateTrailAsync(owner);

        var res = await Upload(owner, trail.Id, Jpeg(), "?lat=37.22");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Photos_AreListedInTheOrderTheyWereTaken()
    {
        var (owner, _) = await api.CreateUserClientAsync("fotosira");
        var trail = await CreateTrailAsync(owner);

        var later = await UploadOkAsync(owner, trail.Id, "?takenAt=2026-07-20T10:00:00Z");
        var earlier = await UploadOkAsync(owner, trail.Id, "?takenAt=2026-07-20T09:00:00Z");

        Assert.Equal([earlier.Id, later.Id], (await ListAsync(owner, trail.Id))!.Select(p => p.Id));
    }
}
