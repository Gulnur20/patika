using Patika.Application.Reviews;

namespace Patika.Api.Endpoints;

public static class ReviewEndpoints
{
    public static IEndpointRouteBuilder MapReviewEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/trails/{id:guid}").WithTags("Reviews");

        // Rotanın yorumları, son güncellenen önce: /api/trails/{id}/reviews?page=1&pageSize=20
        // Erişim rotanınkiyle aynı: gizli rotanınkini sadece sahibi görür.
        group.MapGet("/reviews", async (Guid id, int? page, int? pageSize, ITrailReviewService reviews,
            CancellationToken ct) =>
            await reviews.ListAsync(id, page ?? 1, pageSize ?? 20, ct) is { } list ? Results.Ok(list) : Results.NotFound())
        .WithName("ListTrailReviews")
        .Produces<TrailReviewsResponse>()
        .Produces(StatusCodes.Status404NotFound);

        // Kendi yorumum: yoksa eklenir, varsa güncellenir (PUT: iki kez göndermek tek yorum demek).
        group.MapPut("/review", async (Guid id, SaveReviewRequest request, ITrailReviewService reviews,
            CancellationToken ct) =>
        {
            var result = await reviews.SaveMineAsync(id, request, ct);
            if (result.TrailNotFound) return Results.NotFound();
            return result.Succeeded ? Results.NoContent() : Results.ValidationProblem(result.Errors);
        })
        .RequireAuthorization()
        .WithName("SaveMyReview")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status401Unauthorized);

        group.MapDelete("/review", async (Guid id, ITrailReviewService reviews, CancellationToken ct) =>
            await reviews.DeleteMineAsync(id, ct) ? Results.NoContent() : Results.NotFound())
        .RequireAuthorization()
        .WithName("DeleteMyReview")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }
}
