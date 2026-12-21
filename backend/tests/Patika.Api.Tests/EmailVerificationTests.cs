using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Patika.Application.Auth;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class EmailVerificationTests(PatikaApiFactory api)
{
    [Fact]
    public async Task Register_SendsCode_ThenVerifyMarksEmailConfirmed()
    {
        var (client, auth) = await api.CreateUserClientAsync("dogrula");
        Assert.False(auth.User.EmailConfirmed);

        var code = api.Emails.LastCodeFor(auth.User.Email);
        var res = await client.PostAsJsonAsync("/api/auth/verify-email", new ConfirmEmailRequest(code));

        res.EnsureSuccessStatusCode();
        Assert.True((await res.Content.ReadFromJsonAsync<UserResponse>(PatikaApiFactory.Json))!.EmailConfirmed);
        var me = await client.GetFromJsonAsync<UserResponse>("/api/auth/me", PatikaApiFactory.Json);
        Assert.True(me!.EmailConfirmed);
    }

    [Fact]
    public async Task Verify_WrongCode_Returns400WithCodeField()
    {
        var (client, auth) = await api.CreateUserClientAsync("yanlis");
        var wrong = api.Emails.LastCodeFor(auth.User.Email) == "000000" ? "111111" : "000000";

        var res = await client.PostAsJsonAsync("/api/auth/verify-email", new ConfirmEmailRequest(wrong));

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("\"code\"", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Resend_RightAfterRegister_Returns429()
    {
        var (client, _) = await api.CreateUserClientAsync("tekrar");

        var res = await client.PostAsync("/api/auth/verify-email/send", null);

        Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
        Assert.Contains("retryAfterSeconds", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Verify_WithoutToken_Returns401()
    {
        var res = await api.CreateClient().PostAsJsonAsync("/api/auth/verify-email", new ConfirmEmailRequest("123456"));
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task ForgotPassword_UnknownAccount_Returns204_AndSendsNothing()
    {
        var address = $"yok_{Guid.NewGuid():N}@test.com";

        var res = await api.CreateClient().PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest(address));

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Empty(api.Emails.To(address));
    }

    [Fact]
    public async Task ResetPassword_LogsOutOldSessions_AndNewPasswordWorks()
    {
        var (oldClient, auth) = await api.CreateUserClientAsync("unuttum");
        var anonymous = api.CreateClient();

        var forgot = await anonymous.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest(auth.User.UserName));
        Assert.Equal(HttpStatusCode.NoContent, forgot.StatusCode);
        var code = api.Emails.LastCodeFor(auth.User.Email);
        Assert.Contains("şifre", api.Emails.To(auth.User.Email)[^1].Subject);

        var reset = await anonymous.PostAsJsonAsync("/api/auth/reset-password",
            new ResetPasswordRequest(auth.User.Email, code, "yepyeni-sifre-1"));
        reset.EnsureSuccessStatusCode();
        var newAuth = (await reset.Content.ReadFromJsonAsync<AuthResponse>(PatikaApiFactory.Json))!;

        // Eski telefondaki oturum kapandı; yeni token çalışıyor.
        Assert.Equal(HttpStatusCode.Unauthorized, (await oldClient.GetAsync("/api/auth/me")).StatusCode);
        var newClient = api.CreateClient();
        newClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", newAuth.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await newClient.GetAsync("/api/auth/me")).StatusCode);
        Assert.True(newAuth.User.EmailConfirmed); // kodu e-postadan okuyabildi: adres onun

        var oldLogin = await anonymous.PostAsJsonAsync("/api/auth/login", new LoginRequest(auth.User.UserName, "cok-gizli-sifre"));
        var newLogin = await anonymous.PostAsJsonAsync("/api/auth/login", new LoginRequest(auth.User.UserName, "yepyeni-sifre-1"));
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);

        // Aynı kod ikinci kez kullanılamaz.
        var again = await anonymous.PostAsJsonAsync("/api/auth/reset-password",
            new ResetPasswordRequest(auth.User.Email, code, "baska-sifre-22"));
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_ShortPassword_Returns400()
    {
        var res = await api.CreateClient().PostAsJsonAsync("/api/auth/reset-password",
            new ResetPasswordRequest("biri", "123456", "kisa"));

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("newPassword", await res.Content.ReadAsStringAsync());
    }
}
