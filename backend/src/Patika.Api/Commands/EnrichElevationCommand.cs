using System.Globalization;
using Patika.Application.Elevation;

namespace Patika.Api.Commands;

/// <summary>
/// İrtifası olmayan OpenStreetMap rotalarına yükseklik ekler. Web sunucusunu başlatmaz.
///
///   dotnet run --project src/Patika.Api -- enrich-elevation
///   dotnet run --project src/Patika.Api -- enrich-elevation --limit 10
///
/// Ücretsiz servisin günlük sınırı var; yarıda kalırsa tekrar çalıştırmak kaldığı yerden devam eder.
/// </summary>
public static class EnrichElevationCommand
{
    public const string Name = "enrich-elevation";
    private const int DefaultLimit = 50;

    private const string Usage = """
        Kullanım:
          enrich-elevation              İrtifası olmayan OSM rotalarına yükseklik ekle (en fazla 50)
          enrich-elevation --limit N    En fazla N rota işle
        """;

    public static async Task<int> RunAsync(IServiceProvider services, string[] args, CancellationToken ct = default)
    {
        var limit = args switch
        {
            [] => DefaultLimit,
            ["--limit", var text] when int.TryParse(text, CultureInfo.InvariantCulture, out var n) && n > 0 => n,
            _ => 0
        };
        if (limit == 0)
        {
            Console.Error.WriteLine(Usage);
            return 1;
        }

        using var scope = services.CreateScope();
        var enricher = scope.ServiceProvider.GetRequiredService<IElevationEnricher>();

        Console.WriteLine("Yükseklik servisi (OpenTopoData, SRTM 30 m) ile irtifa ekleniyor...");
        try
        {
            var result = await enricher.EnrichAsync(limit, trail =>
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"  ✓ {trail.Title}: {trail.DistanceMeters / 1000:0.0} km, +{trail.ElevationGainMeters:0} m yokuş, {trail.Difficulty}")),
                ct);

            Console.WriteLine($"""

                İncelenen rota      : {result.Checked}
                İrtifa eklenen      : {result.Enriched}
                Veri bulunamayan    : {result.NoData}
                """);
            if (result.Checked == limit)
                Console.WriteLine("Sınıra ulaşıldı; kalan rotalar için komutu tekrar çalıştırın.");
            return 0;
        }
        catch (Exception e) when (e is HttpRequestException or FormatException
                                       or System.Text.Json.JsonException or TaskCanceledException)
        {
            // O ana kadar işlenen rotalar zaten kaydedildi.
            Console.Error.WriteLine($"İrtifa ekleme yarıda kaldı: {e.Message}");
            return 1;
        }
    }
}
