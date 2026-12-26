using System.Text;
using Patika.Application.Osm;
using Patika.Infrastructure.Osm;

namespace Patika.Infrastructure.Tests;

public class OverpassPointsTests
{
    private static MemoryStream Json(string text) => new(Encoding.UTF8.GetBytes(text));

    [Fact]
    public async Task ParsePoints_UsesNodePosition_AndCenterOfAreas()
    {
        var points = await OverpassJson.ParsePointsAsync(Json("""
            { "elements": [
              { "type": "node", "id": 1, "lat": 37.1, "lon": 28.1, "tags": { "amenity": "drinking_water" } },
              { "type": "way", "id": 2, "center": { "lat": 37.2, "lon": 28.2 }, "nodes": [5, 6], "tags": { "tourism": "camp_site" } },
              { "type": "relation", "id": 3, "tags": { "tourism": "camp_site" } }
            ] }
            """));

        Assert.Equal(["node/1", "way/2"], points.Select(p => p.Ref)); // yeri olmayan atlanır
        Assert.Equal((37.2, 28.2), (points[1].Latitude, points[1].Longitude));
        Assert.Equal("drinking_water", points[0].Tags["amenity"]);
    }

    [Fact]
    public async Task ErrorRemark_IsNotMistakenForAnEmptyArea()
    {
        const string timedOut = """{ "elements": [], "remark": "runtime error: Query timed out in \"query\" at line 3" }""";

        await Assert.ThrowsAsync<FormatException>(() => OverpassJson.ParsePointsAsync(Json(timedOut)));
        await Assert.ThrowsAsync<FormatException>(() => OverpassJson.ParseAsync(Json(timedOut)));
    }

    [Fact]
    public void Query_HasAreaAndAsksForCenters()
    {
        var query = OverpassJson.PointsQuery(new BoundingBox(37, 28, 38, 29));
        Assert.Contains("[bbox:37,28,38,29]", query);
        Assert.Contains("out center;", query);
    }
}
