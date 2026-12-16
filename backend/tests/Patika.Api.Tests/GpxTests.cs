using System.Net;
using System.Net.Http.Json;
using System.Xml.Linq;
using Patika.Application.Trails;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class GpxTests(PatikaApiFactory api)
{
    private static readonly XNamespace Gpx = "http://www.topografix.com/GPX/1/1";

    private static CreateTrailRequest Trail(string title, bool isPublic) =>
        new(title, "Deneme açıklaması", null, isPublic,
        [
            new TrackPointDto(37.2153, 28.3636, 10, DateTimeOffset.UtcNow.AddMinutes(-10)),
            new TrackPointDto(37.2253, 28.3636, 30, DateTimeOffset.UtcNow),
        ]);

    private static async Task<TrailDetailsResponse> CreateAsync(HttpClient client, CreateTrailRequest request) =>
        (await (await client.PostAsJsonAsync("/api/trails", request, PatikaApiFactory.Json))
            .Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!;

    [Fact]
    public async Task PublicTrail_DownloadsAsGpxFile()
    {
        var (owner, auth) = await api.CreateUserClientAsync("gpx");
        var trail = await CreateAsync(owner, Trail("Gökova Sahili", isPublic: true));

        var res = await api.CreateClient().GetAsync($"/api/trails/{trail.Id}/gpx");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("application/gpx+xml", res.Content.Headers.ContentType?.MediaType);
        Assert.Equal("gokova-sahili.gpx", res.Content.Headers.ContentDisposition?.FileName?.Trim('"'));

        var doc = XDocument.Parse(await res.Content.ReadAsStringAsync());
        Assert.Equal("Gökova Sahili", doc.Root!.Element(Gpx + "metadata")!.Element(Gpx + "name")!.Value);
        Assert.Equal(auth.User.UserName, doc.Descendants(Gpx + "author").Single().Element(Gpx + "name")!.Value);
        var points = doc.Descendants(Gpx + "trkpt").ToList();
        Assert.Equal(2, points.Count);
        Assert.Equal("37.2153", points[0].Attribute("lat")!.Value);
        Assert.Equal("30", points[1].Element(Gpx + "ele")!.Value);
    }

    [Fact]
    public async Task PrivateTrail_GpxOnlyForOwner()
    {
        var (owner, _) = await api.CreateUserClientAsync("gpxgizli");
        var (stranger, _) = await api.CreateUserClientAsync("gpxyabanci");
        var trail = await CreateAsync(owner, Trail("Gizli GPX", isPublic: false));
        var url = $"/api/trails/{trail.Id}/gpx";

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.CreateClient().GetAsync(url)).StatusCode);
    }
}
