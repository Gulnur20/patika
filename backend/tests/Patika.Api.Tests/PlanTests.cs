using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NetTopologySuite.Geometries;
using Patika.Application.Elevation;
using Patika.Application.Trails;

namespace Patika.Api.Tests;

/// <summary>Haritada rota planlama: POST /api/trails/plan.</summary>
[Collection(ApiCollection.Name)]
public class PlanTests(PatikaApiFactory api)
{
    /// <summary>Kuzeye gittikçe yükselen sahte arazi: her 0.001 derece (~111 m) için 10 m.</summary>
    private sealed class FakeHill : IElevationSource
    {
        public int Requested { get; private set; }

        public Task<IReadOnlyList<double?>> GetElevationsAsync(IReadOnlyList<Coordinate> points, CancellationToken ct = default)
        {
            Requested += points.Count;
            return Task.FromResult<IReadOnlyList<double?>>(points.Select(p => 500 + (p.Y - 37.2) / 0.001 * 10).Cast<double?>().ToList());
        }
    }

    private sealed class BrokenService : IElevationSource
    {
        public Task<IReadOnlyList<double?>> GetElevationsAsync(IReadOnlyList<Coordinate> points, CancellationToken ct = default) =>
            throw new HttpRequestException("Günlük sınır doldu");
    }

    /// <summary>Kuzeye ~2,2 km, köşeden doğuya ~0,9 km: üç dokunuş.</summary>
    private static PlanTrailRequest Plan(string title = "Planım", bool isPublic = false) =>
        new(title, null, null, isPublic,
        [
            new PlanPoint(37.2000, 28.3600),
            new PlanPoint(37.2200, 28.3600),
            new PlanPoint(37.2200, 28.3700),
        ]);

    private async Task<(HttpClient Client, WebApplicationFactory<Program> Factory)> ClientWith(IElevationSource elevation)
    {
        var (_, auth) = await api.CreateUserClientAsync("planci");
        var factory = api.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton(elevation)));
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return (client, factory);
    }

    [Fact]
    public async Task Plan_IsSavedAsPlannedTrail_WithElevationFromTheMap()
    {
        var hill = new FakeHill();
        var (client, factory) = await ClientWith(hill);
        await using var _ = factory;

        var res = await client.PostAsJsonAsync("/api/trails/plan", Plan(), PatikaApiFactory.Json);
        var trail = await res.Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json);

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        Assert.True(trail!.IsPlanned);
        Assert.False(trail.IsPublic);
        Assert.Null(trail.DurationSeconds); // henüz yürünmedi
        Assert.InRange(trail.DistanceMeters, 3050, 3200); // 2224 + 887
        Assert.True(trail.HasElevation);
        Assert.InRange(trail.ElevationGainMeters, 190, 210); // 0,02 derece kuzey × 10 m/0,001 = 200 m
        Assert.True(trail.EstimatedMinutes > trail.DistanceMeters / 5000 * 60); // yokuş süreyi uzatır

        // Dokunulan noktalar arası ~30 m'de bir sıklaştırıldı: profil iniş-çıkışı yakalasın.
        Assert.InRange(trail.PointCount, 100, 110);
        Assert.Equal(trail.PointCount, hill.Requested);
        var path = await client.GetFromJsonAsync<TrailFeature>($"/api/trails/{trail.Id}/path", PatikaApiFactory.Json);
        Assert.Equal(500, path!.Geometry.Coordinates[0][2], 1);
        Assert.Equal(700, path.Geometry.Coordinates[^1][2], 1);
    }

    [Fact]
    public async Task PlannedTrails_AreListedApart_AndDoNotCountAsWalks()
    {
        var (client, factory) = await ClientWith(new FakeHill());
        await using var _ = factory;
        var walk = await client.PostAsJsonAsync("/api/trails", new CreateTrailRequest("Yürüdüm", null, null, false,
        [
            new TrackPointDto(37.2153, 28.3636, 10, DateTimeOffset.UtcNow.AddMinutes(-10)),
            new TrackPointDto(37.2253, 28.3636, 30, DateTimeOffset.UtcNow),
        ]), PatikaApiFactory.Json);
        walk.EnsureSuccessStatusCode();
        var planned = (await (await client.PostAsJsonAsync("/api/trails/plan", Plan("Gelecek hafta"), PatikaApiFactory.Json))
            .Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!;

        var plans = await client.GetFromJsonAsync<PagedResult<TrailSummaryResponse>>("/api/trails/mine?planned=true", PatikaApiFactory.Json);
        var walks = await client.GetFromJsonAsync<PagedResult<TrailSummaryResponse>>("/api/trails/mine?planned=false", PatikaApiFactory.Json);
        var all = await client.GetFromJsonAsync<PagedResult<TrailSummaryResponse>>("/api/trails/mine", PatikaApiFactory.Json);
        var stats = await client.GetFromJsonAsync<TrailStatsResponse>("/api/trails/mine/stats", PatikaApiFactory.Json);
        var heatmap = await client.GetFromJsonAsync<TrailHeatmapResponse>("/api/trails/mine/heatmap", PatikaApiFactory.Json);

        Assert.Equal(planned.Id, Assert.Single(plans!.Items).Id);
        Assert.True(plans.Items[0].IsPlanned);
        Assert.Equal("Yürüdüm", Assert.Single(walks!.Items).Title);
        Assert.Equal(2, all!.TotalCount);
        Assert.Equal(1, stats!.AllTime.TrailCount);
        Assert.Equal(1, heatmap!.WalkCount);
    }

    [Fact]
    public async Task WhenElevationServiceFails_PlanIsSavedWithoutElevation()
    {
        var (client, factory) = await ClientWith(new BrokenService());
        await using var _ = factory;

        var res = await client.PostAsJsonAsync("/api/trails/plan", Plan(), PatikaApiFactory.Json);
        var trail = await res.Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json);

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        Assert.False(trail!.HasElevation);
        Assert.True(trail.IsPlanned);
    }

    [Fact]
    public async Task PublicPlan_ShowsUpInSearch_MarkedAsPlanned()
    {
        var (client, factory) = await ClientWith(new FakeHill());
        await using var _ = factory;
        var title = $"Önerim {Guid.NewGuid():N}"[..14];
        await client.PostAsJsonAsync("/api/trails/plan", Plan(title, isPublic: true), PatikaApiFactory.Json);

        var nearby = await api.CreateClient().GetFromJsonAsync<PagedResult<TrailSummaryResponse>>(
            "/api/trails/nearby?lat=37.2&lon=28.36&radiusKm=1&pageSize=50", PatikaApiFactory.Json);

        Assert.True(Assert.Single(nearby!.Items, t => t.Title == title).IsPlanned);
    }

    [Fact]
    public async Task InvalidPlans_Return400_AndAnonymous401()
    {
        var (client, _) = await api.CreateUserClientAsync("plangecersiz");

        var onePoint = await client.PostAsJsonAsync("/api/trails/plan",
            new PlanTrailRequest("Tek nokta", null, null, false, [new PlanPoint(37.2, 28.36)]), PatikaApiFactory.Json);
        var tooLong = await client.PostAsJsonAsync("/api/trails/plan",
            new PlanTrailRequest("Çok uzun", null, null, false, [new PlanPoint(37.0, 28.0), new PlanPoint(38.0, 28.0)]), PatikaApiFactory.Json);
        var noTitle = await client.PostAsJsonAsync("/api/trails/plan", Plan(title: " "), PatikaApiFactory.Json);
        var anonymous = await api.CreateClient().PostAsJsonAsync("/api/trails/plan", Plan(), PatikaApiFactory.Json);

        Assert.Equal(HttpStatusCode.BadRequest, onePoint.StatusCode);
        Assert.Contains("points", (await onePoint.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors.Keys);
        Assert.Contains("100 km", await tooLong.Content.ReadAsStringAsync());
        Assert.Contains("title", (await noTitle.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors.Keys);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }
}
