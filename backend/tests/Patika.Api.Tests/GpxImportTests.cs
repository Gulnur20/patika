using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Patika.Application.Trails;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class GpxImportTests(PatikaApiFactory api)
{
    // Geçen yazın bir yürüyüşü: 0.01 derece kuzeye ≈ 1112 m, 30 dakika.
    private const string Hike = """
        <?xml version="1.0" encoding="UTF-8"?>
        <gpx version="1.1" creator="Başka Uygulama" xmlns="http://www.topografix.com/GPX/1/1">
          <metadata><name>Abant Gölü turu</name></metadata>
          <trk><trkseg>
            <trkpt lat="40.6050" lon="31.2800"><ele>1330</ele><time>2025-07-20T06:00:00Z</time></trkpt>
            <trkpt lat="40.6100" lon="31.2800"><ele>1345</ele><time>2025-07-20T06:15:00Z</time></trkpt>
            <trkpt lat="40.6150" lon="31.2800"><ele>1360</ele><time>2025-07-20T06:30:00Z</time></trkpt>
          </trkseg></trk>
        </gpx>
        """;

    private static StringContent Gpx(string xml) => new(xml, Encoding.UTF8, "application/gpx+xml");

    [Fact]
    public async Task ImportGpx_CreatesPrivateTrailWithWalkDateAndDuration()
    {
        var (me, auth) = await api.CreateUserClientAsync("gpxin");
        var (stranger, _) = await api.CreateUserClientAsync("gpxbaska");

        var res = await me.PostAsync("/api/trails/import/gpx?fileName=abant.gpx", Gpx(Hike));
        var trail = await res.Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json);

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        Assert.Equal("Abant Gölü turu", trail!.Title);
        Assert.Equal(auth.User.UserName, trail.OwnerUserName);
        Assert.False(trail.IsPublic); // varsayılan gizli
        Assert.True(trail.HasElevation);
        Assert.Equal(30, trail.ElevationGainMeters, 1);
        Assert.Equal(1800, trail.DurationSeconds);
        Assert.InRange(trail.DistanceMeters, 1100, 1125);
        Assert.Equal(new DateTime(2025, 7, 20, 6, 0, 0, DateTimeKind.Utc), trail.CreatedAt.ToUniversalTime());

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/trails/{trail.Id}")).StatusCode);
    }

    [Fact]
    public async Task ImportGpx_NoNameInFile_UsesFileName_AndCanBePublic()
    {
        var (me, _) = await api.CreateUserClientAsync("gpxad");
        var noName = Hike.Replace("<metadata><name>Abant Gölü turu</name></metadata>", "");

        var res = await me.PostAsync("/api/trails/import/gpx?isPublic=true&fileName=pazar-sabahi.gpx", Gpx(noName));
        var trail = await res.Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json);

        Assert.Equal("pazar-sabahi", trail!.Title);
        Assert.True(trail.IsPublic);
    }

    [Fact]
    public async Task ImportGpx_WithoutLogin_Returns401()
    {
        var res = await api.CreateClient().PostAsync("/api/trails/import/gpx", Gpx(Hike));

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task ImportGpx_BrokenFile_Returns400WithMessage()
    {
        var (me, _) = await api.CreateUserClientAsync("gpxbozuk");

        var res = await me.PostAsync("/api/trails/import/gpx", Gpx("<gpx><trk>"));
        var problem = await res.Content.ReadFromJsonAsync<ValidationProblemDetails>(PatikaApiFactory.Json);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("geçerli bir GPX", Assert.Single(problem!.Errors["gpx"]));
    }

    [Fact]
    public async Task ImportGpx_TooLarge_Returns413()
    {
        var (me, _) = await api.CreateUserClientAsync("gpxbuyuk");
        var huge = new ByteArrayContent(new byte[21 * 1024 * 1024]);

        var res = await me.PostAsync("/api/trails/import/gpx", huge);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, res.StatusCode);
    }
}
