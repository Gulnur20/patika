using Patika.Application.Osm;
using Patika.Infrastructure.Osm;

namespace Patika.Api.Commands;

/// <summary>
/// OpenStreetMap'ten rota aktarma komutu. Web sunucusunu başlatmaz: işini yapar ve kapanır.
///
///   dotnet run --project src/Patika.Api -- import-osm 37.0,28.2,37.4,28.6
///   dotnet run --project src/Patika.Api -- import-osm --file overpass.json
/// </summary>
public static class OsmImportCommand
{
    public const string Name = "import-osm";

    private const string Usage = """
        Kullanım:
          import-osm <güney,batı,kuzey,doğu>   Alanı Overpass API'den çek ve aktar
                                               ör. 37.0,28.2,37.4,28.6 (Muğla çevresi)
          import-osm --file <dosya.json>       Overpass'ten indirilmiş JSON dosyasını aktar
                                               (sunucu yoğunken overpass-turbo.eu'dan indirilebilir)
        """;

    public static async Task<int> RunAsync(IServiceProvider services, string[] args, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;

        try
        {
            IReadOnlyList<OsmRoute> routes;
            if (args is ["--file", var path])
            {
                Console.WriteLine($"Dosya okunuyor: {path}");
                await using var file = File.OpenRead(path);
                routes = await OverpassJson.ParseAsync(file, ct);
            }
            else if (args is [var areaText] && !areaText.StartsWith('-'))
            {
                if (!BoundingBox.TryParse(areaText, out var area, out var error))
                {
                    Console.Error.WriteLine(error);
                    Console.Error.WriteLine(Usage);
                    return 1;
                }
                Console.WriteLine($"Overpass'ten {area} alanındaki yürüyüş rotaları isteniyor (biraz sürebilir)...");
                routes = await sp.GetRequiredService<IOsmRouteSource>().GetHikingRoutesAsync(area, ct);
            }
            else
            {
                Console.Error.WriteLine(Usage);
                return 1;
            }

            var result = await sp.GetRequiredService<IOsmTrailImporter>().ImportAsync(routes, ct);

            Console.WriteLine($"""

                Bulunan OSM rotası : {result.Found}
                Eklenen            : {result.Imported} ({result.TrailsCreated} rota/etap oluştu)
                Zaten vardı        : {result.AlreadyExisting}
                Atlanan            : {result.SkippedTotal}
                """);
            foreach (var (reason, count) in result.Skipped.OrderByDescending(s => s.Value))
                Console.WriteLine($"  - {reason}: {count}");

            return 0;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or FormatException
                                       or System.Text.Json.JsonException or InvalidOperationException
                                       or TaskCanceledException)
        {
            Console.Error.WriteLine($"Aktarım başarısız: {e.Message}");
            return 1;
        }
    }
}
