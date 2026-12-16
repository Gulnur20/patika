using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NetTopologySuite.Geometries;
using Patika.Application.Elevation;
using Patika.Application.Osm;
using Patika.Application.Trails;
using Patika.Domain.Enums;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class ElevationTests(PatikaApiFactory api)
{
    // Kendine ait bölge: Uludağ. Sahte servis sadece bu bölgeye yükseklik verir; diğer testlerin
    // OSM rotaları "veri yok" sayılıp olduğu gibi kalır.
    private const double Lat = 40.07, Lon = 29.22;

    /// <summary>Kuzeye gittikçe yükselen sahte arazi: her 0.001 derece (~111 m) için 20 m.</summary>
    private sealed class FakeMountain : IElevationSource
    {
        public Task<IReadOnlyList<double?>> GetElevationsAsync(IReadOnlyList<Coordinate> points, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<double?>>(points
                .Select(p => Math.Abs(p.X - Lon) < 0.1 ? 1000 + (p.Y - Lat) / 0.001 * 20 : (double?)null)
                .ToList());
    }

    [Fact]
    public async Task EnrichedOsmTrail_HasElevationGainAndZInPath()
    {
        // 0.04 derece ≈ 4.4 km kuzeye, 0.002 derecede bir nokta.
        var coords = Enumerable.Range(0, 21).Select(i => new Coordinate(Lon, Lat + i * 0.002)).ToArray();
        using (var scope = api.Services.CreateScope())
        {
            var imported = await scope.ServiceProvider.GetRequiredService<IOsmTrailImporter>().ImportAsync(
                [new OsmRoute(900_101, new Dictionary<string, string> { ["name"] = "Uludağ yokuşu" }, [coords])]);
            Assert.Equal(1, imported.Imported);
        }

        await using var withFake = api.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddScoped<IElevationSource, FakeMountain>()));
        using (var scope = withFake.Services.CreateScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<IElevationEnricher>().EnrichAsync(1000);
            Assert.True(result.Enriched >= 1);
        }

        var client = api.CreateClient();
        var nearby = await client.GetFromJsonAsync<PagedResult<TrailSummaryResponse>>(
            FormattableString.Invariant($"/api/trails/nearby?lat={Lat}&lon={Lon}&radiusKm=1"), PatikaApiFactory.Json);
        var summary = Assert.Single(nearby!.Items, t => t.Title == "Uludağ yokuşu");

        Assert.True(summary.HasElevation);
        Assert.InRange(summary.ElevationGainMeters, 790, 810); // 40 adım × 20 m = 800 m tırmanış
        Assert.Equal(Difficulty.Hard, summary.Difficulty);   // 600 m üstü yokuş → zor

        var path = await client.GetFromJsonAsync<TrailFeature>($"/api/trails/{summary.Id}/path", PatikaApiFactory.Json);
        Assert.All(path!.Geometry.Coordinates, c => Assert.Equal(3, c.Length)); // [boylam, enlem, irtifa]
        Assert.Equal(1000, path.Geometry.Coordinates[0][2], 1);
        Assert.Equal(1800, path.Geometry.Coordinates[^1][2], 1);
    }
}
