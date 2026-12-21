using Patika.Application.Lists;

namespace Patika.Api.Endpoints;

public static class ListEndpoints
{
    public static IEndpointRouteBuilder MapListEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/lists").WithTags("Lists");

        // Kendi listelerim. ?trailId=... ile her listede o rota var mı (containsTrail).
        group.MapGet("/mine", async (Guid? trailId, ITrailListService lists, CancellationToken ct) =>
            Results.Ok(await lists.ListMineAsync(trailId, ct)))
        .RequireAuthorization()
        .WithName("ListMyTrailLists")
        .Produces<IReadOnlyList<TrailListSummary>>();

        group.MapPost("/", async (SaveTrailListRequest request, ITrailListService lists, CancellationToken ct) =>
            ToResult(await lists.CreateAsync(request, ct), created: true))
        .RequireAuthorization()
        .WithName("CreateTrailList")
        .Produces<TrailListSummary>(StatusCodes.Status201Created)
        .ProducesValidationProblem();

        // Liste ve rotaları. Gizli listeyi sadece sahibi görür; gizli rotaları da sadece sahipleri.
        group.MapGet("/{id:guid}", async (Guid id, ITrailListService lists, CancellationToken ct) =>
            await lists.GetAsync(id, ct) is { } list ? Results.Ok(list) : Results.NotFound())
        .WithName("GetTrailList")
        .Produces<TrailListDetails>()
        .Produces(StatusCodes.Status404NotFound);

        group.MapPut("/{id:guid}", async (Guid id, SaveTrailListRequest request, ITrailListService lists, CancellationToken ct) =>
            ToResult(await lists.UpdateAsync(id, request, ct)))
        .RequireAuthorization()
        .WithName("UpdateTrailList")
        .Produces<TrailListSummary>()
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:guid}", async (Guid id, ITrailListService lists, CancellationToken ct) =>
            await lists.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound())
        .RequireAuthorization()
        .WithName("DeleteTrailList")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        // Rota ekle/çıkar: PUT iki kez gönderilse de tek kayıt.
        group.MapPut("/{id:guid}/trails/{trailId:guid}", async (Guid id, Guid trailId, ITrailListService lists,
            CancellationToken ct) =>
        {
            var change = await lists.AddTrailAsync(id, trailId, ct);
            return change.Result switch
            {
                ListChangeResult.Ok => Results.NoContent(),
                ListChangeResult.Invalid => Results.ValidationProblem(change.Errors),
                _ => Results.NotFound()
            };
        })
        .RequireAuthorization()
        .WithName("AddTrailToList")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:guid}/trails/{trailId:guid}", async (Guid id, Guid trailId, ITrailListService lists,
            CancellationToken ct) =>
            await lists.RemoveTrailAsync(id, trailId, ct) ? Results.NoContent() : Results.NotFound())
        .RequireAuthorization()
        .WithName("RemoveTrailFromList")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        // Profildeki herkese açık listeler.
        app.MapGet("/api/users/{userName}/lists", async (string userName, ITrailListService lists, CancellationToken ct) =>
            await lists.ListPublicByUserAsync(userName, ct) is { } found ? Results.Ok(found) : Results.NotFound())
        .WithTags("Lists")
        .WithName("ListUserTrailLists")
        .Produces<IReadOnlyList<TrailListSummary>>()
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    private static IResult ToResult(ListChange change, bool created = false) => change.Result switch
    {
        ListChangeResult.Ok when created => Results.Created($"/api/lists/{change.List!.Id}", change.List),
        ListChangeResult.Ok => Results.Ok(change.List),
        ListChangeResult.Invalid => Results.ValidationProblem(change.Errors),
        _ => Results.NotFound()
    };
}
