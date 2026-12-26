using Patika.Api.Commands;
using Patika.Application.Osm;

namespace Patika.Api.Tests;

public class TileRunnerTests
{
    private static readonly BoundingBox A = new(36, 30, 37, 31), B = new(36, 31, 37, 32), C = new(36, 32, 37, 33);

    private static TileRunner Runner(TextWriter? output = null) => new(TimeSpan.Zero, TimeSpan.Zero, 3, output ?? TextWriter.Null);

    [Fact]
    public async Task Blocked_tile_is_retried_without_starting_over()
    {
        var calls = new List<BoundingBox>();
        var failed = await Runner().RunAsync([A, B, C], (tile, _) =>
        {
            calls.Add(tile);
            return tile == B && calls.Count(c => c == B) < 3
                ? throw new HttpRequestException("Connection refused")
                : Task.FromResult("tamam");
        });

        Assert.Empty(failed);
        Assert.Equal([A, B, B, B, C], calls);
    }

    [Fact]
    public async Task Tile_that_never_works_is_reported_and_the_rest_continues()
    {
        var output = new StringWriter();
        var failed = await Runner(output).RunAsync([A, B], (tile, _) =>
            tile == A ? throw new FormatException("yarım cevap") : Task.FromResult("5 nokta"));

        Assert.Equal([A], failed);
        Assert.Contains("5 nokta", output.ToString());
    }

    [Fact]
    public async Task Unexpected_errors_are_not_hidden() =>
        await Assert.ThrowsAsync<ArgumentException>(() =>
            Runner().RunAsync([A], (_, _) => throw new ArgumentException("kod hatası")));
}
