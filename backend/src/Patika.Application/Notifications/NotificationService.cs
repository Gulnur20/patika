using Microsoft.Extensions.Logging;
using Patika.Application.Abstractions;
using Patika.Application.Common;
using Patika.Application.Conditions;
using Patika.Domain.Entities;

namespace Patika.Application.Notifications;

public sealed record NotificationResponse(
    Guid Id,
    NotificationType Type,
    Guid TrailId,
    string TrailTitle,
    bool TrailIsMine, // "rotana" mı "favori rotana" mı
    string ActorUserName,
    int? Rating,
    TrailConditionType? ConditionType,
    int Count,
    DateTime CreatedAt,
    bool IsRead);

public sealed record NotificationsResponse(IReadOnlyList<NotificationResponse> Items, int UnreadCount, int Page, int PageSize);

/// <summary>POST /api/notifications/read: boş ya da yoksa hepsi.</summary>
public sealed record MarkNotificationsReadRequest(IReadOnlyList<Guid>? Ids);

public sealed record PushTokenRequest(string Token);

/// <summary>
/// Olaylar olunca kime bildirim gideceğine karar verir. Kural: kendi yaptığın şey için bildirim almazsın;
/// rotanın sahibi her şeyi, favorisine ekleyenler sadece yolu kullanılmaz yapan uyarıları (yol kapalı, hasar) duyar.
/// Bildirim yazılamazsa asıl işlem (yorum, fotoğraf) yine başarılı sayılır.
/// </summary>
public interface INotifier
{
    Task ReviewAddedAsync(Guid trailId, Guid ownerId, Guid actorId, int rating, CancellationToken ct = default);
    Task PhotoAddedAsync(Guid trailId, Guid ownerId, Guid actorId, CancellationToken ct = default);
    Task ConditionReportedAsync(Guid trailId, Guid ownerId, Guid actorId, TrailConditionType type, CancellationToken ct = default);
}

public sealed class Notifier(
    INotificationRepository notifications,
    IPushQueue push,
    TimeProvider clock,
    ILogger<Notifier> logger) : INotifier
{
    public Task ReviewAddedAsync(Guid trailId, Guid ownerId, Guid actorId, int rating, CancellationToken ct = default) =>
        SafelyAsync(() => CreateAsync(NotificationType.Review, trailId, ownerId, actorId, [ownerId], rating, null, ct));

    public Task PhotoAddedAsync(Guid trailId, Guid ownerId, Guid actorId, CancellationToken ct = default) =>
        SafelyAsync(async () =>
        {
            if (ownerId == actorId) return;
            // Galeriden 10 fotoğraf eklenince 10 bildirim değil, "10 fotoğraf ekledi" (ve tek push).
            if (await notifications.TryMergeUnreadPhotoAsync(ownerId, trailId, actorId, Now, ct)) return;
            await CreateAsync(NotificationType.Photo, trailId, ownerId, actorId, [ownerId], null, null, ct);
        });

    public Task ConditionReportedAsync(Guid trailId, Guid ownerId, Guid actorId, TrailConditionType type,
        CancellationToken ct = default) =>
        SafelyAsync(async () =>
        {
            List<Guid> recipients = [ownerId];
            if (TrailConditionRules.IsSerious(type))
                recipients.AddRange(await notifications.GetFavoriterIdsAsync(trailId, ct));
            await CreateAsync(NotificationType.Condition, trailId, ownerId, actorId, recipients, null, type, ct);
        });

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private async Task CreateAsync(NotificationType type, Guid trailId, Guid ownerId, Guid actorId, IEnumerable<Guid> recipients,
        int? rating, TrailConditionType? conditionType, CancellationToken ct)
    {
        var to = recipients.Where(id => id != actorId).Distinct().ToList();
        if (to.Count == 0) return;
        if (await notifications.GetNamesAsync(trailId, actorId, ct) is not { } names) return;

        var now = Now;
        await notifications.AddAsync(to.Select(userId => new Notification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Type = type,
            TrailId = trailId,
            ActorId = actorId,
            Rating = rating,
            ConditionType = conditionType,
            CreatedAt = now
        }).ToList(), ct);

        var targets = await notifications.GetPushTargetsAsync(to, ct);
        if (targets.Count == 0) return;
        push.Enqueue(targets.Select(target =>
        {
            var (title, body) = NotificationTexts.Push(type, names, rating, conditionType,
                ownTrail: target.UserId == ownerId, english: target.Language == "en");
            return new PushMessage(target.Token, title, body, trailId);
        }).ToList());
    }

    private async Task SafelyAsync(Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "Bildirim oluşturulamadı");
        }
    }
}

/// <summary>Telefona giden anlık bildirimin metni. Telefonun diline göre (kayıt anında saklanan).</summary>
public static class NotificationTexts
{
    public static (string Title, string Body) Push(NotificationType type, NotificationNames names, int? rating,
        TrailConditionType? condition, bool ownTrail, bool english)
    {
        string T(string tr, string en) => english ? en : tr;
        var actor = names.ActorUserName;
        var trail = names.TrailTitle;
        return type switch
        {
            NotificationType.Review => (
                T("Yeni yorum ⭐", "New review ⭐"),
                T($"{actor} “{trail}” rotana {rating} yıldız verdi.", $"{actor} gave your trail “{trail}” {rating} stars.")),
            NotificationType.Photo => (
                T("Yeni fotoğraf 📷", "New photo 📷"),
                T($"{actor} “{trail}” rotana fotoğraf ekledi.", $"{actor} added a photo to your trail “{trail}”.")),
            _ => (
                T("Yol durumu ⚠️", "Trail condition ⚠️"),
                ownTrail
                    ? T($"{actor} “{trail}” rotan için bildirdi: {ConditionName(condition, false)}.",
                        $"{actor} reported on your trail “{trail}”: {ConditionName(condition, true)}.")
                    : T($"{actor} favori rotan “{trail}” için bildirdi: {ConditionName(condition, false)}.",
                        $"{actor} reported on your favorite trail “{trail}”: {ConditionName(condition, true)}."))
        };
    }

    public static string ConditionName(TrailConditionType? type, bool english) => (type, english) switch
    {
        (TrailConditionType.Closed, false) => "yol kapalı",
        (TrailConditionType.Closed, true) => "trail closed",
        (TrailConditionType.Damaged, false) => "köprü / yol hasarlı",
        (TrailConditionType.Damaged, true) => "bridge / path damaged",
        (TrailConditionType.FallenTree, false) => "devrilmiş ağaç",
        (TrailConditionType.FallenTree, true) => "fallen tree",
        (TrailConditionType.Muddy, false) => "çamurlu",
        (TrailConditionType.Muddy, true) => "muddy",
        (TrailConditionType.Overgrown, false) => "bitki kaplamış",
        (TrailConditionType.Overgrown, true) => "overgrown",
        (TrailConditionType.SnowIce, false) => "kar / buz",
        (TrailConditionType.SnowIce, true) => "snow / ice",
        (TrailConditionType.NoWater, false) => "su kaynağı kurumuş",
        (TrailConditionType.NoWater, true) => "water source dry",
        (_, false) => "diğer",
        (_, true) => "other"
    };
}

/// <summary>Bildirim kutusu: liste, okunmamış sayısı, okundu işaretleme ve telefonun push adresi.</summary>
public interface INotificationInboxService
{
    Task<NotificationsResponse> ListAsync(int page, int pageSize, CancellationToken ct = default);
    Task<int> CountUnreadAsync(CancellationToken ct = default);
    Task MarkReadAsync(MarkNotificationsReadRequest request, CancellationToken ct = default);

    /// <summary>Geçersiz adres verilirse false.</summary>
    Task<bool> SavePushTokenAsync(PushTokenRequest request, CancellationToken ct = default);

    Task RemovePushTokenAsync(PushTokenRequest request, CancellationToken ct = default);
}

public sealed class NotificationInboxService(INotificationRepository notifications, ICurrentUser currentUser, TimeProvider clock)
    : INotificationInboxService
{
    public const int MaxMarkIds = 100;

    public async Task<NotificationsResponse> ListAsync(int page, int pageSize, CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        var query = new Trails.TrailListQuery(page, pageSize).Normalize();
        var items = await notifications.ListAsync(userId, query.Page, query.PageSize, ct);
        return new NotificationsResponse(items, await notifications.CountUnreadAsync(userId, ct), query.Page, query.PageSize);
    }

    public Task<int> CountUnreadAsync(CancellationToken ct = default) =>
        notifications.CountUnreadAsync(currentUser.RequireUserId(), ct);

    public Task MarkReadAsync(MarkNotificationsReadRequest request, CancellationToken ct = default) =>
        notifications.MarkReadAsync(currentUser.RequireUserId(),
            (request.Ids ?? []).Distinct().Take(MaxMarkIds).ToList(), clock.GetUtcNow().UtcDateTime, ct);

    public async Task<bool> SavePushTokenAsync(PushTokenRequest request, CancellationToken ct = default)
    {
        if (!IsExpoToken(request.Token)) return false;
        await notifications.SavePushTokenAsync(request.Token.Trim(), currentUser.RequireUserId(),
            Lang.IsEnglish ? "en" : "tr", clock.GetUtcNow().UtcDateTime, ct);
        return true;
    }

    public async Task RemovePushTokenAsync(PushTokenRequest request, CancellationToken ct = default)
    {
        if (IsExpoToken(request.Token))
            await notifications.DeletePushTokensAsync([request.Token.Trim()], ct);
    }

    /// <summary>Expo adresleri "ExponentPushToken[...]" biçiminde.</summary>
    public static bool IsExpoToken(string? token) =>
        token?.Trim() is { Length: > 20 and <= 200 } t
        && (t.StartsWith("ExponentPushToken[", StringComparison.Ordinal) || t.StartsWith("ExpoPushToken[", StringComparison.Ordinal))
        && t.EndsWith(']');
}
