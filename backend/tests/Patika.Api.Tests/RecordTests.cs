using System.Net;
using System.Net.Http.Json;
using Patika.Application.Trails;

namespace Patika.Api.Tests;

/// <summary>Kişisel rekor: GET /api/trails/{id}/record.</summary>
[Collection(ApiCollection.Name)]
public class RecordTests(PatikaApiFactory api)
{
    /// <summary>
    /// Aynı kuzey yolu (~2,2 km, 110 m'de bir nokta). Her yürüyüş için kendine ait bir bölge (lon) seçiliyor:
    /// testler aynı veritabanını paylaşıyor ama her kullanıcı sadece kendi yürüyüşleriyle karşılaştırılır.
    /// </summary>
    private static CreateTrailRequest Walk(DateTimeOffset start, int minutes, double lon, double latOffset = 0) =>
        new("Sabah turu", null, null, false,
            Enumerable.Range(0, 21)
                .Select(i => new TrackPointDto(37.30 + latOffset + i * 0.001, lon, 100 + i, start.AddMinutes(minutes * i / 20.0)))
                .ToList());

    private static async Task<TrailDetailsResponse> SaveAsync(HttpClient client, CreateTrailRequest walk)
    {
        var res = await client.PostAsJsonAsync("/api/trails", walk, PatikaApiFactory.Json);
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<TrailDetailsResponse>(PatikaApiFactory.Json))!;
    }

    private static Task<TrailRecordResponse?> RecordAsync(HttpClient client, Guid id) =>
        client.GetFromJsonAsync<TrailRecordResponse>($"/api/trails/{id}/record", PatikaApiFactory.Json);

    [Fact]
    public async Task ThirdWalkOfTheSameRoute_IsComparedWithMyEarlierWalks()
    {
        var (me, _) = await api.CreateUserClientAsync("rekor");
        var (someoneElse, _) = await api.CreateUserClientAsync("rekorbaska");
        var now = DateTimeOffset.UtcNow;
        const double lon = 28.41;

        var first = await SaveAsync(me, Walk(now.AddDays(-20), 50, lon));
        var second = await SaveAsync(me, Walk(now.AddDays(-10), 45, lon + 0.0003)); // GPS ~25 m kaymış
        await SaveAsync(me, Walk(now.AddDays(-5), 40, lon, latOffset: 0.05)); // başka yer: sayılmaz
        await SaveAsync(someoneElse, Walk(now.AddDays(-3), 30, lon)); // başkası: sayılmaz
        var third = await SaveAsync(me, Walk(now.AddHours(-2), 42, lon));

        var record = await RecordAsync(me, third.Id);

        Assert.Equal(3, record!.Attempts);
        Assert.Equal(1, record.Rank);
        Assert.True(record.IsBest);
        Assert.Equal(second.Id, record.Previous!.TrailId);
        Assert.Equal(45 * 60, record.Previous.DurationSeconds);
        Assert.Equal(second.Id, record.Best!.TrailId);

        var firstRecord = await RecordAsync(me, first.Id);
        Assert.Null(firstRecord!.Previous); // ilk yürüyüşten önce yok
        Assert.Equal(3, firstRecord.Rank); // en yavaşı
    }

    [Fact]
    public async Task FirstWalk_IsAttemptOne()
    {
        var (me, _) = await api.CreateUserClientAsync("rekorilk");

        var walk = await SaveAsync(me, Walk(DateTimeOffset.UtcNow.AddHours(-1), 40, 28.43));
        var record = await RecordAsync(me, walk.Id);

        Assert.Equal(1, record!.Attempts);
        Assert.False(record.IsBest);
    }

    [Fact]
    public async Task SomeoneElsesWalk_OrNoDuration_Returns404()
    {
        var (me, _) = await api.CreateUserClientAsync("rekorsahip");
        var (other, _) = await api.CreateUserClientAsync("rekormerak");
        var walk = await SaveAsync(me, Walk(DateTimeOffset.UtcNow.AddHours(-1), 40, 28.45));
        var withoutTimes = await SaveAsync(me, new CreateTrailRequest("Saatsiz", null, null, false,
            [new TrackPointDto(37.3, 28.45), new TrackPointDto(37.31, 28.45)]));

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/trails/{walk.Id}/record")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await me.GetAsync($"/api/trails/{withoutTimes.Id}/record")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync($"/api/trails/{walk.Id}/record")).StatusCode);
    }
}
