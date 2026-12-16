using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Patika.Application.Auth;
using Patika.Application.Trails;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class DeleteAccountTests(PatikaApiFactory api)
{
    private const string Password = "cok-gizli-sifre"; // CreateUserClientAsync'in kullandığı şifre

    private static CreateTrailRequest Trail(bool isPublic) =>
        new("Silinecek rota", null, null, isPublic,
        [
            new TrackPointDto(37.2153, 28.3636, 10, DateTimeOffset.UtcNow.AddMinutes(-10)),
            new TrackPointDto(37.2253, 28.3636, 30, DateTimeOffset.UtcNow),
        ]);

    private static Task<HttpResponseMessage> DeleteMe(HttpClient client, string password) =>
        client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/auth/me")
        {
            Content = JsonContent.Create(new DeleteAccountRequest(password))
        });

    [Fact]
    public async Task Delete_RemovesAccountAndAllTrails_AndOldTokenStopsWorking()
    {
        var (client, auth) = await api.CreateUserClientAsync("silinen");
        var trail = (await (await client.PostAsJsonAsync("/api/trails", Trail(isPublic: true), PatikaApiFactory.Json))
            .Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!;

        var res = await DeleteMe(client, Password);
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);

        // Herkese açık rotası da gitti: başkası da göremiyor.
        Assert.Equal(HttpStatusCode.NotFound, (await api.CreateClient().GetAsync($"/api/trails/{trail.Id}")).StatusCode);

        // Eski token artık hiçbir şeye yaramıyor (30 günlük süresi dolmamış olsa da).
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/trails", Trail(isPublic: false), PatikaApiFactory.Json)).StatusCode);

        // Aynı bilgilerle giriş yapılamaz; kullanıcı adı yeniden alınabilir.
        var login = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(auth.User.UserName, Password));
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        var again = await api.CreateClient().PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(auth.User.UserName, auth.User.Email, Password));
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task WrongPassword_KeepsAccount()
    {
        var (client, _) = await api.CreateUserClientAsync("silinmeyen");

        var res = await DeleteMe(client, "yanlis-sifre");
        var problem = await res.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(["Şifre hatalı."], problem!.Errors["password"]);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task WithoutSignIn_Returns401()
    {
        var res = await DeleteMe(api.CreateClient(), Password);

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }
}
