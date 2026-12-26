using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Patika.Api.Commands;
using Patika.Api.Endpoints;
using Patika.Api.OpenApi;
using Patika.Api.Services;
using Patika.Application;
using Patika.Application.Abstractions;
using Patika.Application.Common;
using Patika.Infrastructure;
using Patika.Infrastructure.Auth;
using Patika.Infrastructure.Persistence;

// "import-osm ...", "import-points ..." veya "enrich-elevation ..." ile çalıştırılırsa sunucu açılmaz:
// komut işini yapar ve program kapanır (bkz. Commands klasörü).
var command = args is [OsmImportCommand.Name or PointImportCommand.Name or EnrichElevationCommand.Name, ..] ? args[0] : null;

var builder = WebApplication.CreateBuilder(command is null ? args : []);

// Komutlarda her SQL sorgusunun ekrana yazılması özeti boğar: sadece uyarı ve hatalar.
if (command is not null)
    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Logging:LogLevel:Default"] = "Warning",
        ["Logging:LogLevel:Microsoft.AspNetCore"] = "Warning"
    });

// OpenAPI: API'nin "kullanım kılavuzu"nu (/openapi/v1.json) otomatik üretir; /docs onu sayfa olarak gösterir.
builder.Services.AddPatikaOpenApi();

// JSON'da zorluk 1/2/3 yerine "Easy"/"Moderate"/"Hard" yazılsın.
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// ─── Kimlik doğrulama (JWT) ─────────────────────────────────────────────────────
// Her istekte "Authorization: Bearer <token>" başlığına bakılır; imza, süre,
// kimin ürettiği (issuer) ve kimin için (audience) kontrol edilir.
var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // "sub" adını "sub" olarak bırak, uzun Microsoft adlarına çevirme
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = JwtTokenService.CreateSigningKey(jwt),
            NameClaimType = JwtRegisteredClaimNames.UniqueName,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
        // Token 30 gün geçerli; bu sürede hesap silinirse ya da şifre sıfırlanırsa eski token'la hâlâ
        // istek atılabilirdi. İmza doğru olsa da kullanıcı artık yoksa ya da token'daki şifre numarası
        // eskiyse reddet (birincil anahtarla tek, çok hızlı bir sorgu).
        o.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var sub = context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
                // Bu özellikten önce verilmiş token'larda numara yok: onlar 0 sayılır.
                var version = int.TryParse(context.Principal?.FindFirst(ITokenService.VersionClaim)?.Value, out var v) ? v : 0;
                var users = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                if (!Guid.TryParse(sub, out var userId)
                    || await users.GetTokenVersionAsync(userId, context.HttpContext.RequestAborted) != version)
                    context.Fail("Bu hesap artık yok ya da şifresi değişti.");
            }
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();

// ─── İstek sınırı ──────────────────────────────────────────────────────────────
// Kayıt/giriş için her IP adresine dakikada belli sayıda deneme hakkı.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(AuthEndpoints.RateLimitPolicy, http =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = http.RequestServices.GetRequiredService<IConfiguration>()
                    .GetValue("RateLimiting:AuthPermitPerMinute", 10),
                Window = TimeSpan.FromMinutes(1)
            }));
});

// ─── Vekil sunucu (proxy) arkasında çalışma ─────────────────────────────────────
// Render gibi platformlarda istekler önce platformun sunucusuna gelir, o da API'ye iletir.
// API'ye göre bütün istekler aynı IP'den gelir: istek sınırı herkes için TEK sayaç olur.
// Gerçek adres "X-Forwarded-For" başlığında. Bu başlığa sadece önümüzde gerçekten bir proxy
// varken güvenilmeli (yoksa herkes sahte IP yazıp sınırı aşar), o yüzden ayarla açılıyor.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Platformun proxy adresleri önceden bilinmiyor; ForwardLimit=1 ile sadece en sondaki
    // (platformun eklediği) adres okunur, kullanıcının kendi yazdıkları dikkate alınmaz.
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
    o.ForwardLimit = 1;
});

var app = builder.Build();

if (app.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
    app.UseForwardedHeaders(); // en başta: sonraki her şey gerçek IP'yi ve https'i görsün


// Geliştirmede ve Docker'da (Database__MigrateOnStartup=true): veritabanını son migration'a getir.
// Gerçek yayında bunu ayrı ve kontrollü bir adımda yapmak daha güvenli, o yüzden varsayılan kapalı.
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await DevDataSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<PatikaDbContext>());
}

if (command is not null)
{
    Environment.ExitCode = command switch
    {
        OsmImportCommand.Name => await OsmImportCommand.RunAsync(app.Services, args[1..]),
        PointImportCommand.Name => await PointImportCommand.RunAsync(app.Services, args[1..]),
        _ => await EnrichElevationCommand.RunAsync(app.Services, args[1..])
    };
    return;
}

if (!app.Environment.IsDevelopment())
{
    // Telefon geliştirme sırasında API'ye düz http ile bağlanacak,
    // bu yüzden https yönlendirmesini sadece yayında açıyoruz.
    app.UseHttpsRedirection();
}

// Mesaj dili: uygulama "Accept-Language: en" gönderirse hata mesajları İngilizce döner.
app.Use(async (context, next) =>
{
    Lang.IsEnglish = Lang.PrefersEnglish(context.Request.Headers.AcceptLanguage);
    await next(context);
});

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Veritabanına da ulaşabiliyorsa "ok", ulaşamıyorsa 503 döner.
app.MapGet("/health", async (PatikaDbContext db) =>
{
    var dbOk = await db.Database.CanConnectAsync();
    var body = new { status = dbOk ? "ok" : "degraded", app = "Patika", database = dbOk ? "ok" : "unreachable" };
    return dbOk ? Results.Ok(body) : Results.Json(body, statusCode: StatusCodes.Status503ServiceUnavailable);
})
.WithName("Health");

app.MapAuthEndpoints();
app.MapTrailEndpoints();
app.MapPhotoEndpoints();
app.MapReviewEndpoints();
app.MapConditionEndpoints();
app.MapPointEndpoints();
app.MapLongTrailEndpoints();
app.MapNotificationEndpoints();
app.MapListEndpoints();
app.MapUserEndpoints();
app.MapWebPages();
app.MapPatikaDocs();

app.Run();

// Entegrasyon testleri (WebApplicationFactory) bu sınıfa erişebilsin diye.
public partial class Program;
