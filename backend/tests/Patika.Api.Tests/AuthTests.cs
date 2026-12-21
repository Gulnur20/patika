using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Patika.Application.Auth;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class AuthTests(PatikaApiFactory api)
{
    [Fact]
    public async Task Register_ThenMe_ReturnsTheSameUser()
    {
        var (client, auth) = await api.CreateUserClientAsync("ayse");

        var me = await client.GetFromJsonAsync<UserResponse>("/api/auth/me", PatikaApiFactory.Json);

        Assert.Equal(auth.User.Id, me!.Id);
        Assert.StartsWith("ayse_", me.UserName);
        Assert.True(auth.ExpiresAt > DateTime.UtcNow.AddDays(29));
    }

    [Fact]
    public async Task Register_SameUserNameInDifferentCase_Returns409()
    {
        var (_, auth) = await api.CreateUserClientAsync("mehmet");
        var client = api.CreateClient();

        var res = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(auth.User.UserName.ToUpperInvariant(), "baska@test.com", "cok-gizli-sifre"));

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Contains("Bu kullanıcı adı alınmış.", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Register_InvalidData_Returns400WithTurkishMessages()
    {
        var res = await api.CreateClient().PostAsJsonAsync("/api/auth/register", new RegisterRequest("a", "mail-yok", "123"));

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadAsStringAsync();
        Assert.Contains("userName", body);
        Assert.Contains("email", body);
        Assert.Contains("password", body);
    }

    [Fact]
    public async Task Messages_FollowAcceptLanguage_TurkishByDefault()
    {
        var turkish = await api.CreateClient().PostAsJsonAsync("/api/auth/register", new RegisterRequest("a", "mail-yok", "123"));

        var englishClient = api.CreateClient();
        englishClient.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-GB");
        var english = await englishClient.PostAsJsonAsync("/api/auth/register", new RegisterRequest("a", "mail-yok", "123"));
        var login = await englishClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("kimse-yok", "yanlis-sifre"));

        Assert.Contains("Geçerli bir e-posta adresi gir.", await turkish.Content.ReadAsStringAsync());
        Assert.Contains("Enter a valid email address.", await english.Content.ReadAsStringAsync());
        Assert.Contains("Wrong username/email or password.", await login.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Register_TakenUserName_InEnglish_AfterDatabaseQuery()
    {
        // Mesaj veritabanı sorgusundan (await) sonra seçiliyor: dil bilgisi istek boyunca kalmalı.
        var (_, auth) = await api.CreateUserClientAsync("emre");
        var client = api.CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");

        var res = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(auth.User.UserName, "emre-baska@test.com", "cok-gizli-sifre"));

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Contains("This username is taken.", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401_RightPassword_Returns200()
    {
        var (_, auth) = await api.CreateUserClientAsync("zeynep");
        var client = api.CreateClient();

        var wrong = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(auth.User.UserName, "yanlis-sifre"));
        var right = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(auth.User.Email, "cok-gizli-sifre"));

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.OK, right.StatusCode);
    }

    [Fact]
    public async Task Me_WithoutToken_Returns401()
    {
        var res = await api.CreateClient().GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Me_WithTamperedToken_Returns401()
    {
        var (_, auth) = await api.CreateUserClientAsync("hacker");
        var client = api.CreateClient();

        // Token'ın son harfini değiştir: imza artık tutmaz.
        var token = auth.AccessToken;
        var tampered = token[..^1] + (token[^1] == 'A' ? 'B' : 'A');
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tampered);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }
}
