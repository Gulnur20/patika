using Patika.Application.LongTrails;

namespace Patika.Api.Endpoints;

public static class LongTrailEndpoints
{
    public static IEndpointRouteBuilder MapLongTrailEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/long-trails").WithTags("LongTrails");

        // Uzun parkurlar (Likya Yolu, Efeler Yolu…), en uzundan kısaya. Giriş yapılmışsa kaç etabını yürüdüğüm.
        group.MapGet("/", async (ILongTrailService trails, CancellationToken ct) => Results.Ok(await trails.ListAsync(ct)))
        .WithName("ListLongTrails")
        .Produces<IReadOnlyList<LongTrailSummary>>();

        // Bir parkurun etapları sırayla: /api/long-trails/efeler-yolu
        group.MapGet("/{key}", async (string key, ILongTrailService trails, CancellationToken ct) =>
            await trails.GetAsync(key, ct) is { } details ? Results.Ok(details) : Results.NotFound())
        .WithName("GetLongTrail")
        .Produces<LongTrailDetails>()
        .Produces(StatusCodes.Status404NotFound);

        // "Bu etabı yürüdüm" işareti. Yürüyüş kaydedilince kendiliğinden konur; bu, uygulamadan önce yürünenler için.
        app.MapPut("/api/trails/{id:guid}/walked", async (Guid id, ILongTrailService trails, CancellationToken ct) =>
            await trails.SetWalkedAsync(id, walked: true, ct) ? Results.NoContent() : Results.NotFound())
        .RequireAuthorization()
        .WithTags("LongTrails")
        .WithName("MarkStageWalked")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status401Unauthorized);

        app.MapDelete("/api/trails/{id:guid}/walked", async (Guid id, ILongTrailService trails, CancellationToken ct) =>
        {
            await trails.SetWalkedAsync(id, walked: false, ct);
            return Results.NoContent();
        })
        .RequireAuthorization()
        .WithTags("LongTrails")
        .WithName("UnmarkStageWalked")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }
}
