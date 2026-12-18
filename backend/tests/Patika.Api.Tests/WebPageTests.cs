using System.Net;
using System.Net.Http.Json;
using Patika.Application.Auth;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class WebPageTests(PatikaApiFactory api)
{
    private const string Password = "cok-gizli-sifre"; // CreateUserClientAsync'in kullandığı şifre

    private Task<HttpResponseMessage> SubmitDelete(string login, string password) =>
        api.CreateClient().PostAsync("/hesap-silme", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["login"] = login,
            ["password"] = password
        }));

    private Task<HttpResponseMessage> Login(string login) =>
        api.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(login, Password));

    [Theory]
    [InlineData("/gizlilik", "Gizlilik politikası")]
    [InlineData("/hesap-silme", "Hesabımı kalıcı olarak sil")]
    public async Task Pages_AreServedAsLockedDownHtml(string path, string expectedText)
    {
        var res = await api.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("text/html", res.Content.Headers.ContentType!.MediaType);
        Assert.Contains(expectedText, await res.Content.ReadAsStringAsync());
        Assert.Contains("default-src 'none'", res.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task DeleteForm_WithCorrectPassword_DeletesTheAccount()
    {
        var (_, auth) = await api.CreateUserClientAsync("websil");

        var res = await SubmitDelete(auth.User.Email, Password); // e-postayla da olur

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("silindi", await res.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(auth.User.UserName)).StatusCode);
    }

    [Fact]
    public async Task DeleteForm_WithWrongPassword_KeepsTheAccount()
    {
        var (_, auth) = await api.CreateUserClientAsync("webyanlis");

        var res = await SubmitDelete(auth.User.UserName, "yanlis-sifre");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("Hesap silinmedi", await res.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await Login(auth.User.UserName)).StatusCode);
    }

    [Fact]
    public async Task DeleteForm_UnknownUser_GetsTheSameAnswerAsAWrongPassword()
    {
        var res = await SubmitDelete("boyle-biri-yok", Password);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode); // "kullanıcı yok" demiyor: kayıtlı adlar öğrenilemez
        Assert.Contains("Hesap silinmedi", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task DeleteForm_DoesNotEchoInput()
    {
        var res = await SubmitDelete("<script>alert(1)</script>", "x");

        Assert.DoesNotContain("<script>", await res.Content.ReadAsStringAsync());
    }
}
