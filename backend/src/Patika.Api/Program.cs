using System.Text.Json.Serialization;
using Patika.Api.Endpoints;
using Patika.Api.Services;
using Patika.Application;
using Patika.Application.Abstractions;
using Patika.Infrastructure;
using Patika.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// OpenAPI: API'nin "kullanım kılavuzu"nu (/openapi/v1.json) otomatik üretir.
builder.Services.AddOpenApi();

// JSON'da zorluk 1/2/3 yerine "Easy"/"Moderate"/"Hard" yazılsın.
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// GEÇİCİ: Adım 9'da JWT ile gerçek kullanıcıya geçeceğiz.
builder.Services.AddScoped<ICurrentUser, DemoCurrentUser>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    // Geliştirmede: migration'ları uygula ve demo kullanıcıyı ekle.
    using var scope = app.Services.CreateScope();
    await DevDataSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<PatikaDbContext>());
}
else
{
    // Telefon geliştirme sırasında API'ye düz http ile bağlanacak,
    // bu yüzden https yönlendirmesini sadece yayında açıyoruz.
    app.UseHttpsRedirection();
}

// Veritabanına da ulaşabiliyorsa "ok", ulaşamıyorsa 503 döner.
app.MapGet("/health", async (PatikaDbContext db) =>
{
    var dbOk = await db.Database.CanConnectAsync();
    var body = new { status = dbOk ? "ok" : "degraded", app = "Patika", database = dbOk ? "ok" : "unreachable" };
    return dbOk ? Results.Ok(body) : Results.Json(body, statusCode: StatusCodes.Status503ServiceUnavailable);
})
.WithName("Health");

app.MapTrailEndpoints();

app.Run();
