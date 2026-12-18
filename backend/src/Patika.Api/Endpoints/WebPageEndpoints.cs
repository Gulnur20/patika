using System.Reflection;
using Patika.Application.Auth;

namespace Patika.Api.Endpoints;

/// <summary>
/// Uygulamanın dışından, tarayıcıda açılan sayfalar. Google Play iki bağlantı istiyor:
/// gizlilik politikası ve uygulama olmadan hesap silme yolu.
/// </summary>
public static class WebPageEndpoints
{
    private const string Html = "text/html; charset=utf-8";
    private const string MessageSlot = "<!--MESAJ-->";

    // Sayfalar DLL'in içine gömülü (EmbeddedResource): Docker imajında ayrı dosya kopyalamaya gerek yok.
    private static readonly string PrivacyPage = Load("gizlilik.html");
    private static readonly string DeletePage = Load("hesap-silme.html");

    public static IEndpointRouteBuilder MapWebPages(this IEndpointRouteBuilder app)
    {
        app.MapGet("/gizlilik", (HttpContext http) => Page(http, PrivacyPage))
            .ExcludeFromDescription();

        app.MapGet("/hesap-silme", (HttpContext http) => Page(http, DeletePage))
            .ExcludeFromDescription();

        // Tarayıcı formu. Çerez/oturum kullanmadığımız için (şifre formun içinde) başka bir sitenin bu formu
        // kullanıcı adına göndermesi (CSRF) bir şey kazandırmaz; yine de sayfa sadece kendi adresine gönderiyor.
        app.MapPost("/hesap-silme", async (HttpContext http, IAuthService auth, CancellationToken ct) =>
        {
            var form = await http.Request.ReadFormAsync(ct);
            var result = await auth.DeleteWithCredentialsAsync(new LoginRequest(form["login"].ToString(), form["password"].ToString()), ct);

            // Kullanıcının yazdığı hiçbir şeyi sayfaya geri basmıyoruz: sadece sabit mesajlar (XSS riski yok).
            var message = result == DeleteAccountResult.Deleted
                ? "<p class=\"ok\">Hesabın ve bütün verilerin silindi. Patika'yı kullandığın için teşekkürler. 🥾</p>"
                : "<p class=\"err\">Kullanıcı adı/e-posta ya da şifre yanlış. Hesap silinmedi.</p>";
            http.Response.StatusCode = result == DeleteAccountResult.Deleted ? StatusCodes.Status200OK : StatusCodes.Status400BadRequest;
            return Page(http, DeletePage.Replace(MessageSlot, message));
        })
        .DisableAntiforgery()
        .RequireRateLimiting(AuthEndpoints.RateLimitPolicy) // şifre denemesi: giriş gibi sınırlı
        .ExcludeFromDescription();

        return app;
    }

    private static IResult Page(HttpContext http, string html)
    {
        // Sayfada betik yok; tarayıcıya da hiçbir betik, dış kaynak, çerçeveye alınma izni vermiyoruz.
        http.Response.Headers.ContentSecurityPolicy =
            "default-src 'none'; style-src 'unsafe-inline'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
        http.Response.Headers.XContentTypeOptions = "nosniff";
        http.Response.Headers.CacheControl = "no-store";
        return Results.Content(html, Html);
    }

    private static string Load(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Patika.Api.Web.{name}")
            ?? throw new InvalidOperationException($"Gömülü sayfa bulunamadı: {name}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
