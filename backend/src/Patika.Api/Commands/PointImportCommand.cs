using Patika.Application.Osm;
using Patika.Application.Points;

namespace Patika.Api.Commands;

/// <summary>
/// OpenStreetMap'ten su ve mola noktalarını (çeşme, kamp, barınak, manzara, piknik) aktarır. Web sunucusunu başlatmaz.
///
///   dotnet run --project src/Patika.Api -- import-points                      içinden rota geçen bütün kareler
///   dotnet run --project src/Patika.Api -- import-points 37.0,28.0,38.0,29.0  tek alan (boşlukla ayırıp birden çok da yazılabilir)
///
/// Tekrar çalıştırmak güvenli: alanın eski noktaları yenileriyle değişir.
/// </summary>
public static class PointImportCommand
{
    public const string Name = "import-points";

    public static async Task<int> RunAsync(IServiceProvider services, string[] args, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var importer = scope.ServiceProvider.GetRequiredService<IMapPointImporter>();

        IReadOnlyList<BoundingBox> tiles;
        if (args is [])
            tiles = await scope.ServiceProvider.GetRequiredService<IMapPointRepository>().ListTrailTilesAsync(ct);
        else if (args.All(a => BoundingBox.TryParse(a, out _, out _)))
            tiles = [.. args.Select(a => { BoundingBox.TryParse(a, out var area, out _); return area; })];
        else
        {
            Console.Error.WriteLine("Kullanım: import-points [güney,batı,kuzey,doğu ...]   (alan verilmezse rota geçen bütün kareler)");
            return 1;
        }

        var total = 0;
        var failed = await TileRunner.Polite().RunAsync(tiles, async (tile, token) =>
        {
            var count = await importer.ImportAsync(tile, token);
            total += count;
            return $"{count} nokta";
        }, ct);

        Console.WriteLine($"\nToplam nokta   : {total}\nBaşarısız kare : {failed.Count}");
        foreach (var tile in failed) Console.WriteLine($"  - import-points {tile}");
        return failed.Count == 0 ? 0 : 1;
    }
}
