using Patika.Application.Osm;
using Patika.Application.Points;

namespace Patika.Api.Commands;

/// <summary>
/// OpenStreetMap'ten su ve mola noktalarını (çeşme, kamp, barınak, manzara, piknik) aktarır. Web sunucusunu başlatmaz.
///
///   dotnet run --project src/Patika.Api -- import-points                      içinden rota geçen bütün kareler
///   dotnet run --project src/Patika.Api -- import-points 37.0,28.0,38.0,29.0  tek alan
///
/// Tekrar çalıştırmak güvenli: alanın eski noktaları yenileriyle değişir.
/// </summary>
public static class PointImportCommand
{
    public const string Name = "import-points";

    /// <summary>Kareler arası bekleme: Overpass ücretsiz bir kamu sunucusu, art arda yüklenmeyelim.</summary>
    private static readonly TimeSpan PauseBetweenTiles = TimeSpan.FromSeconds(10);

    public static async Task<int> RunAsync(IServiceProvider services, string[] args, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var importer = scope.ServiceProvider.GetRequiredService<IMapPointImporter>();

        IReadOnlyList<BoundingBox> tiles;
        if (args is [])
            tiles = await scope.ServiceProvider.GetRequiredService<IMapPointRepository>().ListTrailTilesAsync(ct);
        else if (args is [var text] && BoundingBox.TryParse(text, out var area, out _))
            tiles = [area];
        else
        {
            Console.Error.WriteLine("Kullanım: import-points [güney,batı,kuzey,doğu]   (alan verilmezse rota geçen bütün kareler)");
            return 1;
        }

        var failed = new List<BoundingBox>();
        var total = 0;
        for (var i = 0; i < tiles.Count; i++)
        {
            Console.Write($"[{i + 1}/{tiles.Count}] {tiles[i]} ... ");
            try
            {
                var count = await importer.ImportAsync(tiles[i], ct);
                total += count;
                Console.WriteLine($"{count} nokta");
            }
            catch (Exception e) when (OsmImportCommand.IsExpected(e) && !ct.IsCancellationRequested)
            {
                Console.WriteLine($"başarısız: {e.Message}");
                failed.Add(tiles[i]);
            }
            if (i < tiles.Count - 1) await Task.Delay(PauseBetweenTiles, ct);
        }

        Console.WriteLine($"\nToplam nokta   : {total}\nBaşarısız kare : {failed.Count}");
        foreach (var tile in failed) Console.WriteLine($"  - import-points {tile}");
        return failed.Count == 0 ? 0 : 1;
    }
}
