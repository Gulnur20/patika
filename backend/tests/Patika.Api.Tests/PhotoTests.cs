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
    public async Task OthersCanAddToPublicTrail_EachDeletesOwn_OwnerDeletesAny()
    {
        var (owner, ownerAuth) = await api.CreateUserClientAsync("fotosahip");
        var (hiker, hikerAuth) = await api.CreateUserClientAsync("fotoyuruyen");
        var (third, _) = await api.CreateUserClientAsync("fotouclu");
        var trail = await CreateTrailAsync(owner);

        var ownerPhoto = await UploadOkAsync(owner, trail.Id);
        var hikerPhoto = await UploadOkAsync(hiker, trail.Id);
        Assert.Equal(hikerAuth.User.UserName, hikerPhoto.UserName);
        Assert.True(hikerPhoto.CanDelete);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Upload(api.CreateClient(), trail.Id, Jpeg())).StatusCode);

        // Kim neyi silebilir: rotanın sahibi hepsini, ekleyen kendisininkini, başkası hiçbirini.
        var forOwner = (await ListAsync(owner, trail.Id))!.ToDictionary(p => p.Id);
        var forHiker = (await ListAsync(hiker, trail.Id))!.ToDictionary(p => p.Id);
        var forThird = (await ListAsync(third, trail.Id))!;
        Assert.Equal(ownerAuth.User.UserName, forOwner[ownerPhoto.Id].UserName);
        Assert.True(forOwner[ownerPhoto.Id].CanDelete && forOwner[hikerPhoto.Id].CanDelete);
        Assert.False(forHiker[ownerPhoto.Id].CanDelete);
        Assert.True(forHiker[hikerPhoto.Id].CanDelete);
        Assert.All(forThird, p => Assert.False(p.CanDelete));
        Assert.All((await ListAsync(api.CreateClient(), trail.Id))!, p => Assert.False(p.CanDelete));

        Assert.Equal(HttpStatusCode.NotFound, (await hiker.DeleteAsync($"/api/photos/{ownerPhoto.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await third.DeleteAsync($"/api/photos/{hikerPhoto.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/photos/{hikerPhoto.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/photos/{ownerPhoto.Id}")).StatusCode);

        Assert.Empty((await ListAsync(owner, trail.Id))!);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(ownerPhoto.ImageUrl)).StatusCode);
    }

    [Fact]
    public async Task Uploader_CanDeleteOwnPhotoOnSomeoneElsesTrail()
    {
        var (owner, _) = await api.CreateUserClientAsync("fotosahip2");
        var (hiker, _) = await api.CreateUserClientAsync("fotoyuruyen2");
        var trail = await CreateTrailAsync(owner);
        var photo = await UploadOkAsync(hiker, trail.Id);

        Assert.Equal(HttpStatusCode.NoContent, (await hiker.DeleteAsync($"/api/photos/{photo.Id}")).StatusCode);
        Assert.Empty((await ListAsync(owner, trail.Id))!);
    }

    [Fact]
    public async Task NobodyElse_CanAddToPrivateTrail()
    {
        var (owner, _) = await api.CreateUserClientAsync("fotogizli2");
        var (stranger, _) = await api.CreateUserClientAsync("fotomerakli");
        var trail = await CreateTrailAsync(owner, isPublic: false);

        Assert.Equal(HttpStatusCode.NotFound, (await Upload(stranger, trail.Id, Jpeg())).StatusCode);
    }

    [Fact]
    public async Task OthersPhoto_IsLocatedFromTheirOwnWalk_NotFromTheOwnersTimes()
    {
        var (owner, _) = await api.CreateUserClientAsync("fotosahip3");
        var (hiker, _) = await api.CreateUserClientAsync("fotoyuruyen3");
        var (idle, _) = await api.CreateUserClientAsync("fotoevde");
        var now = DateTimeOffset.UtcNow;
        var trail = await CreateTrailAsync(owner); // sahibi bu çizgide 20 dk önce ile şimdi arasında yürümüş

        // Yürüyen aynı yolu kayıt açıkken yürüdü: 10 dk önce 37.2153, şimdi 37.2253.
        var walk = new CreateTrailRequest("Benim yürüyüşüm", null, null, false,
        [
            new TrackPointDto(37.2153, 28.3636, 10, now.AddMinutes(-10)),
            new TrackPointDto(37.2253, 28.3636, 30, now),
        ]);
        Assert.Equal(HttpStatusCode.Created, (await hiker.PostAsJsonAsync("/api/trails", walk, PatikaApiFactory.Json)).StatusCode);

        var located = await UploadOkAsync(hiker, trail.Id, $"?takenAt={TakenAt(now.AddMinutes(-5))}");
        // Aynı saatte çekilmiş ama kendi kaydı yok: sahibinin saatleri ona ait değil, konum boş.
        var unknown = await UploadOkAsync(idle, trail.Id, $"?takenAt={TakenAt(now.AddMinutes(-5))}");

        Assert.Equal(37.2203, located.Latitude!.Value, 4);
        Assert.Null(unknown.Latitude);
    }

    [Fact]
    public async Task OthersPhoto_TakenOnAWalkElsewhere_StaysWithoutLocation()
    {
        var (owner, _) = await api.CreateUserClientAsync("fotosahip4");
        var (hiker, _) = await api.CreateUserClientAsync("fotoyuruyen4");
        var now = DateTimeOffset.UtcNow;
        var trail = await CreateTrailAsync(owner);

        // O saatte İstanbul'da yürüyormuş: Muğla'daki rotanın haritasına konmamalı.
        var walk = new CreateTrailRequest("İstanbul yürüyüşü", null, null, false,
        [
            new TrackPointDto(41.0082, 28.9784, 10, now.AddMinutes(-10)),
            new TrackPointDto(41.0182, 28.9784, 30, now),
        ]);
        await hiker.PostAsJsonAsync("/api/trails", walk, PatikaApiFactory.Json);

        var photo = await UploadOkAsync(hiker, trail.Id, $"?takenAt={TakenAt(now.AddMinutes(-5))}");

        Assert.Null(photo.Latitude);
    }

    [Fact]
    public async Task DeletingUploadersAccount_RemovesTheirPhotosFromOthersTrails()
    {
        var (owner, _) = await api.CreateUserClientAsync("fotosahip5");
        var (hiker, _) = await api.CreateUserClientAsync("fotogiden");
        var trail = await CreateTrailAsync(owner);
        var photo = await UploadOkAsync(hiker, trail.Id);

        var res = await hiker.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/auth/me")
        {
            Content = JsonContent.Create(new Patika.Application.Auth.DeleteAccountRequest("cok-gizli-sifre"))
        });

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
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
