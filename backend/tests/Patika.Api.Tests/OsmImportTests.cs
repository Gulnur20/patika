using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using NetTopologySuite.Geometries;
using Patika.Application.Auth;
using Patika.Application.Osm;
using Patika.Application.Trails;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class OsmImportTests(PatikaApiFactory api)
{
    // Diğer testlerden uzak, kendine ait bir bölge: Bolu dağları.
    private const double Lat = 40.6, Lon = 31.6;

    private static OsmRoute Route(long id, string name) => new(
        id,
        new Dictionary<string, string> { ["name"] = name, ["sac_scale"] = "mountain_hiking" },
        [
            [new Coordinate(Lon, Lat), new Coordinate(Lon, Lat + 0.005)],
            [new Coordinate(Lon, Lat + 0.010), new Coordinate(Lon, Lat + 0.005)], // ters yönde parça
        ]);

    private async Task<OsmImportResult> ImportAsync(params OsmRoute[] routes)
    {
        using var scope = api.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IOsmTrailImporter>().ImportAsync(routes);
    }

    [Fact]
    public async Task ImportedRoute_ShowsUpInNearbySearch_AsOpenStreetMapTrail()
    {
        var result = await ImportAsync(Route(900_001, "Yedigöller patikası"));
        Assert.Equal(1, result.Imported);

        var nearby = await api.CreateClient().GetFromJsonAsync<PagedResult<TrailSummaryResponse>>(
            // Invariant: Türkçe Windows'ta 40.6 → "40,6" yazılır ve API reddeder.
            FormattableString.Invariant($"/api/trails/nearby?lat={Lat}&lon={Lon}&radiusKm=2"), PatikaApiFactory.Json);

        var trail = Assert.Single(nearby!.Items, t => t.Title == "Yedigöller patikası");
        Assert.Equal("OpenStreetMap", trail.OwnerUserName);
        Assert.False(trail.HasElevation);
        Assert.Equal(Patika.Domain.Enums.Difficulty.Moderate, trail.Difficulty);
        Assert.InRange(trail.DistanceMeters, 1100, 1125);

        // Çizgisi de haritaya gelebiliyor.
        var path = await api.CreateClient().GetAsync($"/api/trails/{trail.Id}/path");
        Assert.Equal(HttpStatusCode.OK, path.StatusCode);
    }

    [Fact]
    public async Task ImportingAgain_DoesNotCreateDuplicates()
    {
        await ImportAsync(Route(900_002, "Tekrar"));

        var again = await ImportAsync(Route(900_002, "Tekrar"), Route(900_003, "Yeni"));

        Assert.Equal(1, again.AlreadyExisting);
        Assert.Equal(1, again.Imported);
    }

    [Fact]
    public async Task NobodyCanRegisterAsOpenStreetMap()
    {
        var res = await api.CreateClient().PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("openstreetmap", "sahte@test.com", "cok-gizli-sifre"));

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
