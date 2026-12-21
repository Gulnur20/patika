using Patika.Application.Trails;
using Patika.Application.Users;

namespace Patika.Api.Endpoints;

public static class UserEndpoints
{
    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/users/{userName}").WithTags("Users");

        // Herkese açık profil: /api/users/ayse. Giriş gerekmez; sadece zaten herkese açık olanlar döner.
        group.MapGet("/", async (string userName, IUserProfileService profiles, CancellationToken ct) =>
            await profiles.GetAsync(userName, ct) is { } profile ? Results.Ok(profile) : Results.NotFound())
        .WithName("GetUserProfile")
        .Produces<UserProfileResponse>()
        .Produces(StatusCodes.Status404NotFound);

        // Kullanıcının herkese açık rotaları, yeniden eskiye.
        group.MapGet("/trails", async (string userName, int? page, int? pageSize, IUserProfileService profiles,
            CancellationToken ct) =>
            await profiles.ListTrailsAsync(userName, new TrailListQuery(page ?? 1, pageSize ?? 20), ct) is { } list
                ? Results.Ok(list)
                : Results.NotFound())
        .WithName("ListUserTrails")
        .Produces<PagedResult<TrailSummaryResponse>>()
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
