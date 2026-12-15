using Patika.Application.Trails;

namespace Patika.Api.Endpoints;

public static class TrailEndpoints
{
    public static IEndpointRouteBuilder MapTrailEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/trails").WithTags("Trails");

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

        return app;
    }
}
