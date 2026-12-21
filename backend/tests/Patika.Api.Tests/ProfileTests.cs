using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Patika.Application.Reviews;
using Patika.Application.Trails;
using Patika.Application.Users;
using Patika.Domain.Enums;
using SkiaSharp;

namespace Patika.Api.Tests;

/// <summary>Herkese açık kullanıcı profili: /api/users/{userName}.</summary>
[Collection(ApiCollection.Name)]
public class ProfileTests(PatikaApiFactory api)
{
    private static CreateTrailRequest Trail(string title, bool isPublic, double latStep = 0.01) =>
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

    private static async Task UploadPhotoAsync(HttpClient client, Guid trailId)
    {
        using var surface = SKSurface.Create(new SKImageInfo(200, 150));
        surface.Canvas.Clear(SKColors.SkyBlue);
        using var data = surface.Snapshot().Encode(SKEncodedImageFormat.Jpeg, 80);
        var content = new ByteArrayContent(data.ToArray());
        content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        var form = new MultipartFormDataContent { { content, "photo", "a.jpg" } };
        (await client.PostAsync($"/api/trails/{trailId}/photos", form)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Profile_ShowsOnlyPublicThings()
    {
        var (hiker, auth) = await api.CreateUserClientAsync("profil");
        var (other, _) = await api.CreateUserClientAsync("profilbaska");
        var name = auth.User.UserName;

        var open = await CreateAsync(hiker, Trail("Açık yürüyüş", isPublic: true));
        await CreateAsync(hiker, Trail("Gizli yürüyüş", isPublic: false, latStep: 0.03));
        var othersOpen = await CreateAsync(other, Trail("Başkasının açık rotası", isPublic: true));
        var othersLater = await CreateAsync(other, Trail("Sonra gizlenecek", isPublic: true));

        await hiker.PutAsJsonAsync($"/api/trails/{othersOpen.Id}/review", new SaveReviewRequest(5, "Harika manzara"), PatikaApiFactory.Json);
        await hiker.PutAsJsonAsync($"/api/trails/{othersLater.Id}/review", new SaveReviewRequest(2, null), PatikaApiFactory.Json);
        await UploadPhotoAsync(hiker, othersOpen.Id);
        await UploadPhotoAsync(hiker, othersLater.Id);
        // Rotanın sahibi gizleyince o rotadaki yorum ve fotoğraf da profilden düşer.
        (await other.PutAsJsonAsync($"/api/trails/{othersLater.Id}",
            new UpdateTrailRequest(othersLater.Title, null, Difficulty.Easy, IsPublic: false), PatikaApiFactory.Json)).EnsureSuccessStatusCode();

        var anonymous = api.CreateClient();
        var res = await anonymous.GetAsync($"/api/users/{name.ToUpperInvariant()}"); // büyük/küçük harf fark etmez
        var body = await res.Content.ReadAsStringAsync();
        var profile = await res.Content.ReadFromJsonAsync<UserProfileResponse>(PatikaApiFactory.Json);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(name, profile!.UserName);
        Assert.Equal(1, profile.WalkCount);
        Assert.InRange(profile.TotalDistanceMeters, 1100, 1125);
        Assert.Equal(1, profile.ReviewCount);
        var review = Assert.Single(profile.RecentReviews);
        Assert.Equal(("Başkasının açık rotası", 5, "Harika manzara"), (review.TrailTitle, review.Rating, review.Text));
        Assert.Equal(1, profile.PhotoCount);
        var photo = Assert.Single(profile.RecentPhotos);
        Assert.Equal(othersOpen.Id, photo.TrailId);
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync(photo.ThumbnailUrl)).StatusCode);
        Assert.DoesNotContain("@test.com", body); // e-posta asla
        Assert.DoesNotContain("Gizli yürüyüş", body);

        var trails = await anonymous.GetFromJsonAsync<PagedResult<TrailSummaryResponse>>($"/api/users/{name}/trails", PatikaApiFactory.Json);
        Assert.Equal(open.Id, Assert.Single(trails!.Items).Id);
    }

    [Fact]
    public async Task NewUser_HasAnEmptyProfile()
    {
        var (_, auth) = await api.CreateUserClientAsync("profilyeni");

        var profile = await api.CreateClient().GetFromJsonAsync<UserProfileResponse>(
            $"/api/users/{auth.User.UserName}", PatikaApiFactory.Json);

        Assert.Equal(0, profile!.WalkCount);
        Assert.Empty(profile.RecentReviews);
        Assert.Empty(profile.RecentPhotos);
        Assert.True(profile.JoinedAt > DateTime.UtcNow.AddMinutes(-5));
    }

    [Fact]
    public async Task UnknownUser_Returns404()
    {
        var client = api.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/users/kimse_yok_boyle_biri")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/users/kimse_yok_boyle_biri/trails")).StatusCode);
    }
}
