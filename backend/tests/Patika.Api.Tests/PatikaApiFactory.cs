using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Patika.Application.Abstractions;
using Patika.Application.Auth;
using Testcontainers.PostgreSql;

namespace Patika.Api.Tests;

/// <summary>
/// Testler için gerçek API'yi bellekte çalıştırır. Veritabanı olarak her test çalıştırmasında
/// Docker'da sıfırdan, geçici bir PostGIS açılır ve testler bitince silinir.
/// Böylece testler geliştirme veritabanına dokunmaz ve her bilgisayarda aynı sonucu verir.
/// </summary>
public sealed class PatikaApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgis/postgis:16-3.4")
        .WithDatabase("patika_test")
        .WithUsername("patika")
        .WithPassword("patika")
        .Build();

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task InitializeAsync()
    {
        await _db.StartAsync();

        // Program.cs ayarları uygulama kurulurken okuduğu için ortam değişkeniyle veriyoruz
        // (ortam değişkenleri appsettings dosyalarını ezer).
        Environment.SetEnvironmentVariable("ConnectionStrings__Patika", _db.GetConnectionString());
        Environment.SetEnvironmentVariable("RateLimiting__AuthPermitPerMinute", "10000");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Development: migration'lar açılışta uygulanır, geliştirme JWT anahtarı kullanılır.
        builder.UseEnvironment("Development");

        // E-postalar gerçekten gönderilmez, testler okuyabilsin diye burada toplanır.
        // Push bildirimleri de Expo'ya gitmez.
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IEmailSender>(Emails);
            services.AddSingleton<IPushSender>(Pushes);
        });
    }

    /// <summary>API'nin "gönderdiği" bütün push bildirimleri.</summary>
    public TestPushSender Pushes { get; } = new();

    /// <summary>API'nin "gönderdiği" bütün e-postalar.</summary>
    public TestEmailSender Emails { get; } = new();

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _db.DisposeAsync();
    }

    /// <summary>Rastgele adlı yeni bir kullanıcı açar; token'ı takılı bir HttpClient döner.</summary>
    public async Task<(HttpClient Client, AuthResponse Auth)> CreateUserClientAsync(string prefix = "user")
    {
        var name = $"{prefix}_{Guid.NewGuid():N}"[..20];
        var client = CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(name, $"{name}@test.com", "cok-gizli-sifre"));
        res.EnsureSuccessStatusCode();

        var auth = (await res.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return (client, auth);
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<PatikaApiFactory>
{
    public const string Name = "api";
}
