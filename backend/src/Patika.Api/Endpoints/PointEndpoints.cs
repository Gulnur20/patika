using Patika.Application.Points;

namespace Patika.Api.Endpoints;

public static class PointEndpoints
{
    public static IEndpointRouteBuilder MapPointEndpoints(this IEndpointRouteBuilder app)
    {
        // Rotanın 300 m çevresindeki su ve mola noktaları (OpenStreetMap), rotaya en yakın olan önce.
        // Erişim rotanınkiyle aynı: gizli rotanınkini sadece sahibi görür.
        app.MapGet("/api/trails/{id:guid}/points", async (Guid id, ITrailPointService points, CancellationToken ct) =>
            await points.ListForTrailAsync(id, ct) is { } list ? Results.Ok(list) : Results.NotFound())
        .WithTags("Points")
        .WithName("ListTrailPoints")
        .Produces<IReadOnlyList<MapPointResponse>>()
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
