using Patika.Application.Conditions;

namespace Patika.Api.Endpoints;

public static class ConditionEndpoints
{
    public static IEndpointRouteBuilder MapConditionEndpoints(this IEndpointRouteBuilder app)
    {
        var trail = app.MapGroup("/api/trails/{id:guid}").WithTags("Conditions");

        // Rotanın süresi dolmamış uyarıları ("yol kapalı", "çamurlu"), yeniden eskiye.
        // Erişim rotanınkiyle aynı: gizli rotanınkini sadece sahibi görür.
        trail.MapGet("/conditions", async (Guid id, ITrailConditionService conditions, CancellationToken ct) =>
            await conditions.ListAsync(id, ct) is { } list ? Results.Ok(list) : Results.NotFound())
        .WithName("ListTrailConditions")
        .Produces<IReadOnlyList<TrailConditionResponse>>()
        .Produces(StatusCodes.Status404NotFound);

        // Bildir: aynı türden bildirimin varsa tazelenir (süresi baştan başlar).
        trail.MapPost("/conditions", async (Guid id, ReportConditionRequest request, ITrailConditionService conditions,
            CancellationToken ct) =>
        {
            var result = await conditions.ReportAsync(id, request, ct);
            if (result.TrailNotFound) return Results.NotFound();
            return result.Succeeded ? Results.Ok(result.Condition) : Results.ValidationProblem(result.Errors);
        })
        .RequireAuthorization()
        .WithName("ReportTrailCondition")
        .Produces<TrailConditionResponse>()
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status401Unauthorized);

        // Bildiren ya da rotanın sahibi siler ("düzeldi").
        app.MapDelete("/api/conditions/{id:guid}", async (Guid id, ITrailConditionService conditions, CancellationToken ct) =>
            await conditions.DeleteAsync(id, ct) switch
            {
                DeleteConditionResult.Deleted => Results.NoContent(),
                DeleteConditionResult.Forbidden => Results.Forbid(),
                _ => Results.NotFound()
            })
        .RequireAuthorization()
        .WithTags("Conditions")
        .WithName("DeleteTrailCondition")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
