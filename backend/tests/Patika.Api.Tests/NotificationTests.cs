using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Patika.Application.Conditions;
using Patika.Application.Notifications;
using Patika.Application.Reviews;
using Patika.Application.Trails;
using Patika.Domain.Entities;
using SkiaSharp;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class NotificationTests(PatikaApiFactory api)
{
    private static CreateTrailRequest Trail(string title) =>
        new(title, null, null, true,
        [
            new TrackPointDto(37.2153, 28.3636, 10, DateTimeOffset.UtcNow.AddMinutes(-10)),
            new TrackPointDto(37.2253, 28.3636, 30, DateTimeOffset.UtcNow),
        ]);

    private static async Task<Guid> CreateTrailAsync(HttpClient client, string title = "Bildirimli rota") =>
        (await (await client.PostAsJsonAsync("/api/trails", Trail(title), PatikaApiFactory.Json))
            .Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!.Id;

    private static async Task<NotificationsResponse> InboxAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<NotificationsResponse>("/api/notifications", PatikaApiFactory.Json))!;

    private static Task<HttpResponseMessage> ReviewAsync(HttpClient client, Guid trailId, int rating) =>
        client.PutAsJsonAsync($"/api/trails/{trailId}/review", new SaveReviewRequest(rating, null), PatikaApiFactory.Json);

    private static Task<HttpResponseMessage> ReportAsync(HttpClient client, Guid trailId, TrailConditionType type) =>
        client.PostAsJsonAsync($"/api/trails/{trailId}/conditions", new ReportConditionRequest(type, null, null, null),
            PatikaApiFactory.Json);

    private static string Token() => $"ExponentPushToken[{Guid.NewGuid():N}]";

    [Fact]
    public async Task NewReview_NotifiesOwnerOnce_EditingDoesNot()
    {
        var (owner, _) = await api.CreateUserClientAsync("bildsahip");
        var (walker, walkerAuth) = await api.CreateUserClientAsync("bildyorum");
        var trailId = await CreateTrailAsync(owner, "Karia bildirim");

        await ReviewAsync(walker, trailId, 4);
        await ReviewAsync(walker, trailId, 5); // düzenleme: yeni bildirim yok

        var inbox = await InboxAsync(owner);
        var n = Assert.Single(inbox.Items);
        Assert.Equal(1, inbox.UnreadCount);
        Assert.Equal(NotificationType.Review, n.Type);
        Assert.Equal(walkerAuth.User.UserName, n.ActorUserName);
        Assert.Equal("Karia bildirim", n.TrailTitle);
        Assert.Equal(4, n.Rating);
        Assert.True(n.TrailIsMine);
        Assert.False(n.IsRead);
        Assert.Empty((await InboxAsync(walker)).Items); // kendi yaptığın için bildirim yok
    }

    [Fact]
    public async Task SeveralPhotos_FromSamePerson_AreMergedIntoOne()
    {
        var (owner, _) = await api.CreateUserClientAsync("bildfoto");
        var (walker, _) = await api.CreateUserClientAsync("bildfotocu");
        var trailId = await CreateTrailAsync(owner);

        await UploadAsync(walker, trailId);
        await UploadAsync(walker, trailId);
        await UploadAsync(owner, trailId); // kendi fotoğrafı: bildirim yok

        var n = Assert.Single((await InboxAsync(owner)).Items);
        Assert.Equal(NotificationType.Photo, n.Type);
        Assert.Equal(2, n.Count);
    }

    [Fact]
    public async Task SeriousCondition_AlsoNotifiesFavoriters_MinorOnlyOwner()
    {
        var (owner, _) = await api.CreateUserClientAsync("bilddurum");
        var (fan, _) = await api.CreateUserClientAsync("bildfavori");
        var (reporter, _) = await api.CreateUserClientAsync("bildbildiren");
        var trailId = await CreateTrailAsync(owner);
        await fan.PutAsync($"/api/trails/{trailId}/favorite", null);

        await ReportAsync(reporter, trailId, TrailConditionType.Muddy);
        await ReportAsync(reporter, trailId, TrailConditionType.Closed);
        await ReportAsync(reporter, trailId, TrailConditionType.Closed); // tazeleme: tekrar bildirim yok

        Assert.Equal(2, (await InboxAsync(owner)).Items.Count);
        var fanNotification = Assert.Single((await InboxAsync(fan)).Items);
        Assert.Equal(TrailConditionType.Closed, fanNotification.ConditionType);
        Assert.False(fanNotification.TrailIsMine); // "favori rotanda"
    }

    [Fact]
    public async Task TrailMadePrivate_HidesNotificationFromFavoriters()
    {
        var (owner, _) = await api.CreateUserClientAsync("bildgizle");
        var (fan, _) = await api.CreateUserClientAsync("bildgizlefan");
        var (reporter, _) = await api.CreateUserClientAsync("bildgizlebil");
        var trailId = await CreateTrailAsync(owner);
        await fan.PutAsync($"/api/trails/{trailId}/favorite", null);
        await ReportAsync(reporter, trailId, TrailConditionType.Damaged);
        Assert.Equal(1, (await InboxAsync(fan)).UnreadCount);

        await owner.PutAsJsonAsync($"/api/trails/{trailId}",
            new UpdateTrailRequest("Gizlendi", null, Domain.Enums.Difficulty.Easy, false), PatikaApiFactory.Json);

        var inbox = await InboxAsync(fan);
        Assert.Empty(inbox.Items);
        Assert.Equal(0, inbox.UnreadCount);
        Assert.Single((await InboxAsync(owner)).Items); // sahibi görmeye devam eder
    }

    [Fact]
    public async Task MarkRead_OneThenAll()
    {
        var (owner, _) = await api.CreateUserClientAsync("bildokundu");
        var (a, _) = await api.CreateUserClientAsync("bildokua");
        var (b, _) = await api.CreateUserClientAsync("bildokub");
        var trailId = await CreateTrailAsync(owner);
        await ReviewAsync(a, trailId, 3);
        await ReviewAsync(b, trailId, 5);

        var first = (await InboxAsync(owner)).Items[0];
        await owner.PostAsJsonAsync("/api/notifications/read", new MarkNotificationsReadRequest([first.Id]));
        var count = await owner.GetFromJsonAsync<UnreadCount>("/api/notifications/unread-count", PatikaApiFactory.Json);
        Assert.Equal(1, count!.Count);

        await owner.PostAsJsonAsync("/api/notifications/read", new MarkNotificationsReadRequest(null));
        var inbox = await InboxAsync(owner);
        Assert.Equal(0, inbox.UnreadCount);
        Assert.All(inbox.Items, n => Assert.True(n.IsRead));
    }

    [Fact]
    public async Task Push_GoesToRegisteredPhone_InItsLanguage()
    {
        var (owner, _) = await api.CreateUserClientAsync("bildpush");
        var (walker, walkerAuth) = await api.CreateUserClientAsync("bildpushyor");
        var trailId = await CreateTrailAsync(owner, "Likya push");
        var token = Token();

        var english = api.CreateClient();
        english.DefaultRequestHeaders.Authorization = owner.DefaultRequestHeaders.Authorization;
        english.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
        Assert.Equal(HttpStatusCode.NoContent,
            (await english.PutAsJsonAsync("/api/notifications/push-token", new PushTokenRequest(token))).StatusCode);

        await ReviewAsync(walker, trailId, 5);

        var push = Assert.Single(await api.Pushes.WaitForAsync(token));
        Assert.Equal(trailId, push.TrailId);
        Assert.Equal($"{walkerAuth.User.UserName} gave your trail “Likya push” 5 stars.", push.Body);
    }

    [Fact]
    public async Task Push_UninstalledApp_TokenIsDeleted()
    {
        var (owner, _) = await api.CreateUserClientAsync("bildsilinen");
        var (walker, _) = await api.CreateUserClientAsync("bildsilyor");
        var trailId = await CreateTrailAsync(owner);
        var token = Token();
        api.Pushes.Unregistered[token] = true;
        await owner.PutAsJsonAsync("/api/notifications/push-token", new PushTokenRequest(token));

        await ReviewAsync(walker, trailId, 4);
        await api.Pushes.WaitForAsync(token);
        await Task.Delay(200); // silme gönderimden hemen sonra

        // İkinci olayda o adrese artık gönderilmez.
        var (other, _) = await api.CreateUserClientAsync("bildsilikinci");
        await ReviewAsync(other, trailId, 2);
        await Task.Delay(500);
        Assert.Single(api.Pushes.To(token));
    }

    [Fact]
    public async Task PushToken_InvalidRejected_SignOutRemovesWithoutLogin()
    {
        var (owner, _) = await api.CreateUserClientAsync("bildadres");
        var (walker, _) = await api.CreateUserClientAsync("bildadresyor");
        var trailId = await CreateTrailAsync(owner);
        var token = Token();

        Assert.Equal(HttpStatusCode.BadRequest,
            (await owner.PutAsJsonAsync("/api/notifications/push-token", new PushTokenRequest("rastgele"))).StatusCode);
        await owner.PutAsJsonAsync("/api/notifications/push-token", new PushTokenRequest(token));

        var anonymous = api.CreateClient();
        var delete = new HttpRequestMessage(HttpMethod.Delete, "/api/notifications/push-token")
        {
            Content = JsonContent.Create(new PushTokenRequest(token))
        };
        Assert.Equal(HttpStatusCode.NoContent, (await anonymous.SendAsync(delete)).StatusCode);

        await ReviewAsync(walker, trailId, 4);
        await Task.Delay(500);
        Assert.Empty(api.Pushes.To(token));
        Assert.Single((await InboxAsync(owner)).Items); // kutuda yine var
    }

    [Fact]
    public async Task Inbox_RequiresLogin()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/notifications")).StatusCode);
    }

    private sealed record UnreadCount(int Count);

    private static async Task UploadAsync(HttpClient client, Guid trailId)
    {
        using var surface = SKSurface.Create(new SKImageInfo(400, 300));
        surface.Canvas.Clear(SKColors.SkyBlue);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 80);
        var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(data.ToArray());
        content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(content, "photo", "IMG.jpg");
        var res = await client.PostAsync($"/api/trails/{trailId}/photos", form);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
    }
}
