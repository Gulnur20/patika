using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Patika.Application.Trails;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class TrailSearchTests(PatikaApiFactory api)
{
    // Diğer testlerin rota adlarıyla karışmasın diye her test kendine özgü, uydurma kelimeler kullanır.
    private static CreateTrailRequest Trail(string title, bool isPublic = true, double lat = 39.9, double lon = 32.8) =>
        new(title, null, null, isPublic,
        [
            new TrackPointDto(lat, lon, 10, DateTimeOffset.UtcNow.AddMinutes(-10)),
            new TrackPointDto(lat + 0.01, lon, 30, DateTimeOffset.UtcNow),
        ]);

    private async Task<PagedResult<TrailSummaryResponse>> SearchAsync(string url) =>
        (await api.CreateClient().GetFromJsonAsync<PagedResult<TrailSummaryResponse>>(url, PatikaApiFactory.Json))!;

    private async Task<string[]> TitlesAsync(string q) =>
        (await SearchAsync($"/api/trails/search?q={Uri.EscapeDataString(q)}")).Items.Select(t => t.Title).ToArray();

    [Fact]
    public async Task TurkishLettersAndCase_DoNotMatter()
    {
        var (owner, _) = await api.CreateUserClientAsync("arama");
        await owner.PostAsJsonAsync("/api/trails", Trail("Zıprakoğlu Şelalesi"), PatikaApiFactory.Json);

        // Hepsi aynı rotayı bulmalı.
        foreach (var q in new[] { "zıprakoğlu", "ZIPRAKOGLU", "ziprakoglu", "praKoĞ", "selale" })
            Assert.Contains("Zıprakoğlu Şelalesi", await TitlesAsync(q));
    }

    [Fact]
    public async Task SmallTypo_StillFinds()
    {
        var (owner, _) = await api.CreateUserClientAsync("yazim");
        await owner.PostAsJsonAsync("/api/trails", Trail("Kuvarzena Yaylası"), PatikaApiFactory.Json);

        Assert.Contains("Kuvarzena Yaylası", await TitlesAsync("kuvarzana")); // a ↔ e
    }

    [Fact]
    public async Task ShortWordWithOneWrongLetter_StillFinds()
    {
        // "karya" → "Karia" ile aynı durum: benzerlik tam 0.5, PostgreSQL'in varsayılan eşiği (0.6) kaçırıyordu.
        var (owner, _) = await api.CreateUserClientAsync("kisa");
        await owner.PostAsJsonAsync("/api/trails", Trail("Zorvia Patikası"), PatikaApiFactory.Json);

        Assert.Contains("Zorvia Patikası", await TitlesAsync("zorvya"));
        Assert.DoesNotContain("Zorvia Patikası", await TitlesAsync("borneo")); // alakasız kelime eşleşmez
    }

    [Fact]
    public async Task ExactMatch_ComesBeforeSimilarOnes()
    {
        var (owner, _) = await api.CreateUserClientAsync("sira");
        await owner.PostAsJsonAsync("/api/trails", Trail("Tovrelik Vadisi"), PatikaApiFactory.Json);
        await owner.PostAsJsonAsync("/api/trails", Trail("Tovralik Tepesi"), PatikaApiFactory.Json);

        var titles = await TitlesAsync("tovrelik");

        Assert.Equal("Tovrelik Vadisi", titles[0]);
    }

    [Fact]
    public async Task SeveralWords_AllMustMatch_InAnyOrder()
    {
        var (owner, _) = await api.CreateUserClientAsync("kelime");
        await owner.PostAsJsonAsync("/api/trails", Trail("Drovanka Körfezi (14/25)"), PatikaApiFactory.Json);
        await owner.PostAsJsonAsync("/api/trails", Trail("Drovanka Körfezi (13/25)"), PatikaApiFactory.Json);

        Assert.Equal(["Drovanka Körfezi (14/25)"], await TitlesAsync("drovanka 14"));
        Assert.Equal(["Drovanka Körfezi (14/25)"], await TitlesAsync("14 körfez drovanka"));
        Assert.Equal(["Drovanka Körfezi (14/25)"], await TitlesAsync("drovanka 4")); // tek hane de sayılır
    }

    [Fact]
    public async Task PrivateTrails_AreNotFound()
    {
        var (owner, _) = await api.CreateUserClientAsync("gizliara");
        await owner.PostAsJsonAsync("/api/trails", Trail("Mendrevit Gizli Yol", isPublic: false), PatikaApiFactory.Json);

        Assert.Empty(await TitlesAsync("mendrevit"));
    }

    [Fact]
    public async Task WithLocation_SameNames_NearestFirst_WithDistance()
    {
        var (owner, _) = await api.CreateUserClientAsync("yakin");
        await owner.PostAsJsonAsync("/api/trails", Trail("Pelvona Yolu", lat: 41.0, lon: 29.0), PatikaApiFactory.Json);
        await owner.PostAsJsonAsync("/api/trails", Trail("Pelvona Yolu", lat: 37.0, lon: 28.0), PatikaApiFactory.Json);

        var result = await SearchAsync("/api/trails/search?q=pelvona&lat=37.0&lon=28.0");

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(37.0, result.Items[0].StartLatitude);
        Assert.Equal(0, result.Items[0].DistanceFromYouMeters);
        Assert.True(result.Items[1].DistanceFromYouMeters > 400_000);
    }

    [Fact]
    public async Task LikeWildcards_AreTreatedAsPlainText()
    {
        // "%" her şeyle eşleşseydi bütün rotalar dönerdi.
        var result = await SearchAsync("/api/trails/search?q=%25%25");

        Assert.Equal(0, result.TotalCount);
    }

    [Theory]
    [InlineData("/api/trails/search?q=a", "q")]
    [InlineData("/api/trails/search", "q")]
    [InlineData("/api/trails/search?q=karia&lat=37", "location")]
    public async Task InvalidQueries_Return400(string url, string field)
    {
        var res = await api.CreateClient().GetAsync(url);
        var problem = await res.Content.ReadFromJsonAsync<ValidationProblemDetails>(PatikaApiFactory.Json);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains(field, problem!.Errors.Keys);
    }
}
