using System.Net;
using System.Text.Json;

namespace Patika.Api.Tests;

[Collection(ApiCollection.Name)]
public class DocsTests(PatikaApiFactory api)
{
    [Fact]
    public async Task OpenApiDocument_ListsEndpoints_AndLocksAuthorizedOnes()
    {
        var res = await api.CreateClient().GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        Assert.Equal("Patika API", root.GetProperty("info").GetProperty("title").GetString());
        Assert.Equal("bearer", root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer")
            .GetProperty("scheme").GetString());

        var paths = root.GetProperty("paths");
        var nearby = paths.GetProperty("/api/trails/nearby").GetProperty("get");
        Assert.False(nearby.TryGetProperty("security", out _)); // herkese açık

        var me = paths.GetProperty("/api/auth/me").GetProperty("get");
        Assert.Equal("Bearer", me.GetProperty("security")[0].EnumerateObject().Single().Name); // giriş gerekli
    }

    [Fact]
    public async Task DocsPage_IsServed()
    {
        var res = await api.CreateClient().GetAsync("/docs");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("text/html", res.Content.Headers.ContentType!.MediaType);
        Assert.Contains("Patika API", await res.Content.ReadAsStringAsync());
    }
}
