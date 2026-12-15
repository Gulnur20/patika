using Patika.Infrastructure;
using Patika.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// OpenAPI: API'nin "kullanım kılavuzu"nu (/openapi/v1.json) otomatik üretir.
builder.Services.AddOpenApi();

// Veritabanı bağlantısı (PostgreSQL + PostGIS).
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    // Telefon geliştirme sırasında API'ye düz http ile bağlanacak,
    // bu yüzden https yönlendirmesini sadece yayında açıyoruz.
    app.UseHttpsRedirection();
}

// Sağlık kontrolü: "API ayakta mı?" sorusunun cevabı.
// Veritabanına da ulaşabiliyorsa "ok", ulaşamıyorsa 503 döner.
app.MapGet("/health", async (PatikaDbContext db) =>
{
    var dbOk = await db.Database.CanConnectAsync();
    var body = new { status = dbOk ? "ok" : "degraded", app = "Patika", database = dbOk ? "ok" : "unreachable" };
    return dbOk ? Results.Ok(body) : Results.Json(body, statusCode: StatusCodes.Status503ServiceUnavailable);
})
.WithName("Health");

app.Run();
