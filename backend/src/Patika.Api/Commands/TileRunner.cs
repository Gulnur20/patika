using Patika.Application.Osm;

namespace Patika.Api.Commands;

/// <summary>
/// Alanları kare kare, sunucuyu yormadan işler. Overpass ücretsiz bir kamu sunucusu: art arda istek atınca bağlantıyı
/// bir süre tamamen kapatıyor. O yüzden kareler arasında beklenir; bir kare takılırsa uzunca ara verilip
/// yalnızca o kare yeniden denenir, baştan başlanmaz.
/// </summary>
public sealed class TileRunner(TimeSpan pause, TimeSpan blockedWait, int maxAttempts, TextWriter output)
{
    public static TileRunner Polite() => new(TimeSpan.FromSeconds(60), TimeSpan.FromMinutes(20), 3, Console.Out);

    /// <summary><paramref name="work"/> kareyi işler, ekrana yazılacak özeti döner. Sonuç: hiçbir denemede olmayan kareler.</summary>
    public async Task<IReadOnlyList<BoundingBox>> RunAsync(
        IReadOnlyList<BoundingBox> tiles, Func<BoundingBox, CancellationToken, Task<string>> work, CancellationToken ct = default)
    {
        var failed = new List<BoundingBox>();
        for (var i = 0; i < tiles.Count; i++)
        {
            for (var attempt = 1; ; attempt++)
            {
                output.Write($"[{i + 1}/{tiles.Count}] {tiles[i]} ... ");
                try
                {
                    output.WriteLine(await work(tiles[i], ct));
                    break;
                }
                catch (Exception e) when (OsmImportCommand.IsExpected(e) && !ct.IsCancellationRequested)
                {
                    output.WriteLine($"başarısız: {e.Message}");
                    if (attempt >= maxAttempts)
                    {
                        failed.Add(tiles[i]);
                        break;
                    }
                    output.WriteLine($"  {blockedWait.TotalMinutes:0} dk sonra bu kare yeniden denenecek ({attempt + 1}/{maxAttempts})");
                    await Task.Delay(blockedWait, ct);
                }
            }
            if (i < tiles.Count - 1) await Task.Delay(pause, ct);
        }
        return failed;
    }
}
