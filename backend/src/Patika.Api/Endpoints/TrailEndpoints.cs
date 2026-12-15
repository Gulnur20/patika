using Patika.Application.Trails;

namespace Patika.Api.Endpoints;

public static class TrailEndpoints
{
    public static IEndpointRouteBuilder MapTrailEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/trails").WithTags("Trails");

        // Herkese açık rotalar, en yeniden eskiye: /api/trails?page=1&pageSize=20
        group.MapGet("/", async (int? page, int? pageSize, ITrailService trails, CancellationToken ct) =>
            Results.Ok(await trails.ListPublicAsync(new TrailListQuery(page ?? 1, pageSize ?? 20), ct)))
        .WithName("ListTrails")
        .Produces<PagedResult<TrailSummaryResponse>>();

        // Benim rotalarım (gizliler dahil): "Geçmiş yürüyüşlerim" ekranı bunu kullanacak.
        group.MapGet("/mine", async (int? page, int? pageSize, ITrailService trails, CancellationToken ct) =>
            Results.Ok(await trails.ListMineAsync(new TrailListQuery(page ?? 1, pageSize ?? 20), ct)))
        .WithName("ListMyTrails")
        .Produces<PagedResult<TrailSummaryResponse>>();

        // Telefon yürüyüş bitince GPS noktalarını buraya gönderir.
        group.MapPost("/", async (CreateTrailRequest request, ITrailService trails, CancellationToken ct) =>
        {
            var errors = CreateTrailValidator.Validate(request);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            var created = await trails.CreateAsync(request, ct);
            return Results.CreatedAtRoute("GetTrailById", new { id = created.Id }, created);
        })
        .WithName("CreateTrail")
        .Produces<TrailDetailsResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem();

        group.MapGet("/{id:guid}", async (Guid id, ITrailService trails, CancellationToken ct) =>
            await trails.GetByIdAsync(id, ct) is { } trail
                ? Results.Ok(trail)
                : Results.NotFound())
        .WithName("GetTrailById")
        .Produces<TrailDetailsResponse>()
        .Produces(StatusCodes.Status404NotFound);

        // Haritada çizilecek yol, GeoJSON formatında.
        group.MapGet("/{id:guid}/path", async (Guid id, ITrailService trails, CancellationToken ct) =>
            await trails.GetPathAsync(id, ct) is { } feature
                ? Results.Json(feature, contentType: "application/geo+json")
                : Results.NotFound())
        .WithName("GetTrailPath")
        .Produces<TrailFeature>(contentType: "application/geo+json")
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
