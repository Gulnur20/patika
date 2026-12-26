using Patika.Application.Osm;
using Patika.Infrastructure.Osm;

namespace Patika.Api.Commands;

/// <summary>
/// OpenStreetMap'ten rota aktarma komutu. Web sunucusunu başlatmaz: işini yapar ve kapanır.
///
///   dotnet run --project src/Patika.Api -- import-osm 37.0,28.2,37.4,28.6
///   dotnet run --project src/Patika.Api -- import-osm --file overpass.json
///   dotnet run --project src/Patika.Api -- import-osm turkiye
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
          import-osm turkiye                   Bütün Türkiye: 1°'lik karelerle, sadece sınır içindekiler
                                               (~3 saat; yarıda kalırsa tekrar çalıştır, olanlar atlanır)
          import-osm turkiye <bölge>           Tek bölge: ege, marmara, akdeniz, ic-anadolu, karadeniz,
                                               dogu-anadolu, guneydogu (her biri ~20–50 dk)
          import-osm turkiye <alan>            Tek alan, sadece Türkiye içindekiler (sınıra yakın yerler için)
        """;

    public static async Task<int> RunAsync(IServiceProvider services, string[] args, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;

        try
        {
            if (args is ["turkiye" or "turkey"])
                return await ImportCountryAsync(sp, BoundingBox.Turkey, "TR", ct);
            if (args is ["turkiye" or "turkey", var regionName])
            {
                if (BoundingBox.TurkeyRegions.TryGetValue(regionName.ToLowerInvariant(), out var region))
                    return await ImportCountryAsync(sp, region, "TR", ct);
                if (BoundingBox.TryParse(regionName, out var single, out _))
                    return await ImportCountryAsync(sp, single, "TR", ct);
                Console.Error.WriteLine($"Bilinmeyen bölge: {regionName}. Bölgeler: {string.Join(", ", BoundingBox.TurkeyRegions.Keys)}");
                return 1;
            }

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
                routes = await sp.GetRequiredService<IOsmRouteSource>().GetHikingRoutesAsync(area, ct: ct);
            }
            else
            {
                Console.Error.WriteLine(Usage);
                return 1;
            }

            var result = await sp.GetRequiredService<IOsmTrailImporter>().ImportAsync(routes, ct);
            PrintResult(result);
            return 0;
        }
        catch (Exception e) when (IsExpected(e))
        {
            Console.Error.WriteLine($"Aktarım başarısız: {e.Message}");
            return 1;
        }
    }

    /// <summary>
    /// Bütün ülke: kare kare çek, her kareyi hemen kaydet. Sınırdan geçen rota iki karede de gelir; ikincisinde
    /// "zaten vardı" sayılır. Hiçbir denemede olmayan kareler sonda, tek tek çalıştırılacak komutlarıyla listelenir.
    /// </summary>
    private static async Task<int> ImportCountryAsync(IServiceProvider sp, BoundingBox bounds, string countryCode, CancellationToken ct)
    {
        var source = sp.GetRequiredService<IOsmRouteSource>();
        var importer = sp.GetRequiredService<IOsmTrailImporter>();
        var tiles = bounds.Tiles().ToList();
        int found = 0, trails = 0;

        var failed = await TileRunner.Polite().RunAsync(tiles, async (tile, token) =>
        {
            var routes = await source.GetHikingRoutesAsync(tile, countryCode, token);
            if (routes.Count == 0) return "rota yok";
            var result = await importer.ImportAsync(routes, token);
            found += result.Imported;
            trails += result.TrailsCreated;
            return $"{routes.Count} rota, {result.Imported} yeni ({result.TrailsCreated} etap), {result.AlreadyExisting} zaten vardı, {result.SkippedTotal} atlandı";
        }, ct);

        Console.WriteLine($"""

            Yeni OSM rotası : {found} ({trails} rota/etap oluştu)
            Başarısız kare  : {failed.Count}
            """);
        foreach (var tile in failed)
            Console.WriteLine($"  - import-osm turkiye {tile}");
        return failed.Count == 0 ? 0 : 1;
    }

    internal static bool IsExpected(Exception e) =>
        e is HttpRequestException or IOException or FormatException or System.Text.Json.JsonException
            or InvalidOperationException or TaskCanceledException;

    private static void PrintResult(OsmImportResult result)
    {
        Console.WriteLine($"""

            Bulunan OSM rotası : {result.Found}
            Eklenen            : {result.Imported} ({result.TrailsCreated} rota/etap oluştu)
            Zaten vardı        : {result.AlreadyExisting}
            Atlanan            : {result.SkippedTotal}
            """);
        foreach (var (reason, count) in result.Skipped.OrderByDescending(s => s.Value))
            Console.WriteLine($"  - {reason}: {count}");
    }
}
