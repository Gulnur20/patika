using System.Net;
using System.Net.Http.Json;
using Patika.Application.Reviews;
using Patika.Application.Trails;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class ReviewTests(PatikaApiFactory api)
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

    private static Task<HttpResponseMessage> SaveAsync(HttpClient client, Guid trailId, int rating, string? text = null) =>
        client.PutAsJsonAsync($"/api/trails/{trailId}/review", new SaveReviewRequest(rating, text), PatikaApiFactory.Json);

    private static async Task<TrailReviewsResponse> ListAsync(HttpClient client, Guid trailId, string query = "") =>
        (await client.GetFromJsonAsync<TrailReviewsResponse>($"/api/trails/{trailId}/reviews{query}", PatikaApiFactory.Json))!;

    [Fact]
    public async Task Save_List_Average_AndMyReview()
    {
        var (owner, _) = await api.CreateUserClientAsync("yorumsahip");
        var (ayse, ayseAuth) = await api.CreateUserClientAsync("yorumayse");
        var (mehmet, mehmetAuth) = await api.CreateUserClientAsync("yorummehmet");
        string ayseName = ayseAuth.User.UserName, mehmetName = mehmetAuth.User.UserName;
        var trail = await CreateAsync(owner, "Yorumlu rota");

        Assert.Equal(HttpStatusCode.NoContent, (await SaveAsync(ayse, trail.Id, 5, "  Manzara harika!  ")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SaveAsync(mehmet, trail.Id, 2, "Köprü yıkılmış")).StatusCode);

        var list = await ListAsync(ayse, trail.Id);
        Assert.Equal(2, list.ReviewCount);
        Assert.Equal(3.5, list.AverageRating);
        Assert.Equal([mehmetName, ayseName], list.Items.Select(r => r.UserName)); // son yazılan önce
        Assert.Equal("Manzara harika!", list.MyReview?.Text); // boşluklar kırpıldı
        Assert.True(list.Items.Single(r => r.UserName == ayseName).IsMine);
        Assert.False(list.Items.Single(r => r.UserName == mehmetName).IsMine);

        // Giriş yapmadan da okunur; kendi yorumu yok.
        var anonymous = await ListAsync(api.CreateClient(), trail.Id);
        Assert.Equal(2, anonymous.ReviewCount);
        Assert.Null(anonymous.MyReview);
        Assert.All(anonymous.Items, r => Assert.False(r.IsMine));
    }

    [Fact]
    public async Task SavingAgain_UpdatesTheSameReview_AndMovesItToTop()
    {
        var (owner, _) = await api.CreateUserClientAsync("yorumguncel");
        var (me, meAuth) = await api.CreateUserClientAsync("yorumben");
        var (other, _) = await api.CreateUserClientAsync("yorumdiger");
        var trail = await CreateAsync(owner, "Güncellenen");

        await SaveAsync(me, trail.Id, 4, "Güzel");
        await SaveAsync(other, trail.Id, 3);
        // Aynı anda iki gönderim: ikisi de başarılı, tek kayıt.
        var both = await Task.WhenAll(SaveAsync(me, trail.Id, 1, "Çamur"), SaveAsync(me, trail.Id, 1, "Çamur"));
        Assert.All(both, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));

        var list = await ListAsync(me, trail.Id);
        Assert.Equal(2, list.ReviewCount);
        Assert.Equal(meAuth.User.UserName, list.Items[0].UserName);
        Assert.Equal(1, list.MyReview!.Rating);
        Assert.Equal("Çamur", list.MyReview.Text);
        Assert.True(list.MyReview.UpdatedAt >= list.MyReview.CreatedAt);
    }

    [Fact]
    public async Task OnlyStars_IsEnough_ButInvalidValuesAreRejected()
    {
        var (owner, _) = await api.CreateUserClientAsync("yorumkural");
        var (me, _) = await api.CreateUserClientAsync("yorumkuralben");
        var trail = await CreateAsync(owner, "Kurallı");

        Assert.Equal(HttpStatusCode.NoContent, (await SaveAsync(me, trail.Id, 4, "   ")).StatusCode);
        Assert.Null((await ListAsync(me, trail.Id)).MyReview!.Text);

        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(me, trail.Id, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(me, trail.Id, 6)).StatusCode);
        var tooLong = new string('a', TrailReviewValidator.MaxTextLength + 1);
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(me, trail.Id, 3, tooLong)).StatusCode);
    }

    [Fact]
    public async Task OwnTrail_CannotBeRated()
    {
        var (owner, _) = await api.CreateUserClientAsync("yorumkendi");
        var trail = await CreateAsync(owner, "Kendi rotam");

        var response = await SaveAsync(owner, trail.Id, 5);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("rating", await response.Content.ReadAsStringAsync());
        Assert.Equal(0, (await ListAsync(owner, trail.Id)).ReviewCount);
    }

    [Fact]
    public async Task PrivateTrail_ReviewsAreHidden_AndCannotBeWritten()
    {
        var (owner, _) = await api.CreateUserClientAsync("yorumgizli");
        var (me, _) = await api.CreateUserClientAsync("yorummerak");
        var hidden = await CreateAsync(owner, "Gizli", isPublic: false);

        Assert.Equal(HttpStatusCode.NotFound, (await SaveAsync(me, hidden.Id, 3)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await me.GetAsync($"/api/trails/{hidden.Id}/reviews")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await me.GetAsync($"/api/trails/{Guid.NewGuid()}/reviews")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/trails/{hidden.Id}/reviews")).StatusCode);
    }

    [Fact]
    public async Task WritingRequiresSignIn()
    {
        var (owner, _) = await api.CreateUserClientAsync("yorumgiris");
        var trail = await CreateAsync(owner, "Girişli");
        var anonymous = api.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await SaveAsync(anonymous, trail.Id, 5)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.DeleteAsync($"/api/trails/{trail.Id}/review")).StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesOnlyMyReview_AndIsRepeatable()
    {
        var (owner, _) = await api.CreateUserClientAsync("yorumsil");
        var (me, _) = await api.CreateUserClientAsync("yorumsilben");
        var (other, _) = await api.CreateUserClientAsync("yorumsildiger");
        var trail = await CreateAsync(owner, "Silinen yorum");
        await SaveAsync(me, trail.Id, 2);
        await SaveAsync(other, trail.Id, 4);

        Assert.Equal(HttpStatusCode.NoContent, (await me.DeleteAsync($"/api/trails/{trail.Id}/review")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await me.DeleteAsync($"/api/trails/{trail.Id}/review")).StatusCode);

        var list = await ListAsync(me, trail.Id);
        Assert.Null(list.MyReview);
        Assert.Equal(1, list.ReviewCount);
        Assert.Equal(4.0, list.AverageRating);
    }

    [Fact]
    public async Task DeletingTrailOrAccount_DeletesReviews()
    {
        var (owner, _) = await api.CreateUserClientAsync("yorumcascade");
        var (reviewer, _) = await api.CreateUserClientAsync("yorumcascadeben");
        var keep = await CreateAsync(owner, "Kalan rota");
        var gone = await CreateAsync(owner, "Silinen rota");
        await SaveAsync(reviewer, keep.Id, 5);
        await SaveAsync(reviewer, gone.Id, 5);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/trails/{gone.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/trails/{gone.Id}/reviews")).StatusCode);

        var delete = new HttpRequestMessage(HttpMethod.Delete, "/api/auth/me")
        {
            Content = JsonContent.Create(new { password = "cok-gizli-sifre" }),
        };
        Assert.Equal(HttpStatusCode.NoContent, (await reviewer.SendAsync(delete)).StatusCode);
        Assert.Equal(0, (await ListAsync(owner, keep.Id)).ReviewCount);
    }

    [Fact]
    public async Task Paging_KeepsSummaryForAllReviews()
    {
        var (owner, _) = await api.CreateUserClientAsync("yorumsayfa");
        var trail = await CreateAsync(owner, "Çok yorumlu");
        var names = new List<string>();
        for (var i = 1; i <= 3; i++)
        {
            var (client, auth) = await api.CreateUserClientAsync($"yorumsayfa{i}");
            names.Add(auth.User.UserName);
            await SaveAsync(client, trail.Id, i);
        }

        var second = await ListAsync(owner, trail.Id, "?page=2&pageSize=2");
        Assert.Equal(3, second.ReviewCount);
        Assert.Equal(2.0, second.AverageRating);
        Assert.Single(second.Items);
        Assert.Equal(names[0], second.Items[0].UserName); // ilk yazılan en sonda
    }
}
