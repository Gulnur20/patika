using System.Net;
using System.Net.Http.Json;
using Patika.Application.Auth;

namespace Patika.Api.Tests;

/// <summary>
/// Yayında API bir proxy'nin arkasında: istek sınırı herkese ortak değil, kişinin gerçek IP'sine göre işlemeli.
/// </summary>
[Collection(ApiCollection.Name)]
public class ProxyTests(PatikaApiFactory api)
{
    private const int Limit = 3;

    private HttpClient ClientWith(bool behindProxy) =>
        api.WithWebHostBuilder(b =>
        {
            b.UseSetting("ForwardedHeaders:Enabled", behindProxy ? "true" : "false");
            b.UseSetting("RateLimiting:AuthPermitPerMinute", Limit.ToString());
        }).CreateClient();

    private static async Task<HttpStatusCode> LoginFrom(HttpClient client, string ip)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest("olmayan-kullanici", "yanlis-sifre"))
        };
        req.Headers.Add("X-Forwarded-For", ip);
        return (await client.SendAsync(req)).StatusCode;
    }

    [Fact]
    public async Task Proxy_arkasinda_istek_siniri_her_IP_icin_ayri()
    {
        var client = ClientWith(behindProxy: true);

        for (var i = 0; i < Limit; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, await LoginFrom(client, "203.0.113.7"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginFrom(client, "203.0.113.7"));

        // Başka bir kullanıcı, ilkinin denemelerinden etkilenmez.
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginFrom(client, "198.51.100.20"));
    }

    [Fact]
    public async Task Proxy_yokken_sahte_IP_basligiyla_sinir_asilamaz()
    {
        var client = ClientWith(behindProxy: false);

        for (var i = 0; i < Limit; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, await LoginFrom(client, $"10.0.0.{i}"));

        // Her istekte farklı IP yazsa da hepsi aynı bağlantıdan geldiği için sayılır.
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginFrom(client, "10.0.0.99"));
    }
}
