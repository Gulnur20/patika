using Microsoft.AspNetCore.Mvc;
using Patika.Application.Common;
using Patika.Application.Notifications;

namespace Patika.Api.Endpoints;

public static class NotificationEndpoints
{
    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/notifications").WithTags("Notifications");

        // Bildirim kutusu, yeniden eskiye; okunmamış sayısıyla birlikte.
        group.MapGet("/", async (int? page, int? pageSize, INotificationInboxService inbox, CancellationToken ct) =>
            Results.Ok(await inbox.ListAsync(page ?? 1, pageSize ?? 20, ct)))
        .RequireAuthorization()
        .WithName("ListNotifications")
        .Produces<NotificationsResponse>();

        // Sekmedeki rozet için hafif istek: sadece sayı.
        group.MapGet("/unread-count", async (INotificationInboxService inbox, CancellationToken ct) =>
            Results.Ok(new { count = await inbox.CountUnreadAsync(ct) }))
        .RequireAuthorization()
        .WithName("CountUnreadNotifications");

        // { "ids": [...] } verilenleri, boşsa hepsini okundu yapar.
        group.MapPost("/read", async ([FromBody] MarkNotificationsReadRequest? request, INotificationInboxService inbox,
            CancellationToken ct) =>
        {
            await inbox.MarkReadAsync(request ?? new MarkNotificationsReadRequest(null), ct);
            return Results.NoContent();
        })
        .RequireAuthorization()
        .WithName("MarkNotificationsRead")
        .Produces(StatusCodes.Status204NoContent);

        // Telefonun Expo push adresi: bu hesaba gelen bildirimler bu telefona da gitsin.
        // Metinlerin dili Accept-Language'dan (telefonun dili) alınır.
        group.MapPut("/push-token", async (PushTokenRequest request, INotificationInboxService inbox, CancellationToken ct) =>
            await inbox.SavePushTokenAsync(request, ct)
                ? Results.NoContent()
                : Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["token"] = [Lang.Pick("Geçersiz bildirim adresi.", "Invalid push token.")]
                }))
        .RequireAuthorization()
        .WithName("SavePushToken")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesValidationProblem();

        // Çıkış yapınca: bu telefona artık bildirim gitmesin. Oturum o an kapandığı için giriş istemez;
        // adresi bilen sadece o telefona giden bildirimi durdurabilir.
        group.MapDelete("/push-token", async ([FromBody] PushTokenRequest request, INotificationInboxService inbox,
            CancellationToken ct) =>
        {
            await inbox.RemovePushTokenAsync(request, ct);
            return Results.NoContent();
        })
        .RequireRateLimiting(AuthEndpoints.RateLimitPolicy)
        .WithName("RemovePushToken")
        .Produces(StatusCodes.Status204NoContent);

        return app;
    }
}
