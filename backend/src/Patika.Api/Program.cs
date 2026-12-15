var builder = WebApplication.CreateBuilder(args);

// OpenAPI: API'nin "kullanım kılavuzu"nu (/openapi/v1.json) otomatik üretir.
builder.Services.AddOpenApi();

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
app.MapGet("/health", () => Results.Ok(new { status = "ok", app = "Patika" }))
   .WithName("Health");

app.Run();
