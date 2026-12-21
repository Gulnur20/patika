using Patika.Application.Notifications;
using Patika.Domain.Entities;

namespace Patika.Application.Abstractions;

/// <summary>Bildirim metni için: rotanın adı ve yapan kişinin adı.</summary>
public sealed record NotificationNames(string TrailTitle, string ActorUserName);

public sealed record PushTarget(string Token, Guid UserId, string Language);

public interface INotificationRepository
{
    Task<NotificationNames?> GetNamesAsync(Guid trailId, Guid actorId, CancellationToken ct = default);

    /// <summary>Rotayı favorisine eklemiş kullanıcılar (rota herkese açıksa; gizliyse kimse).</summary>
    Task<IReadOnlyList<Guid>> GetFavoriterIdsAsync(Guid trailId, CancellationToken ct = default);

    Task AddAsync(IReadOnlyList<Notification> notifications, CancellationToken ct = default);

    /// <summary>
    /// Alıcının, aynı kişiden aynı rota için okunmamış fotoğraf bildirimi varsa sayısını artırıp öne alır
    /// ve true döner; yoksa false (yeni bildirim yazılmalı).
    /// </summary>
    Task<bool> TryMergeUnreadPhotoAsync(Guid userId, Guid trailId, Guid actorId, DateTime nowUtc, CancellationToken ct = default);

    /// <summary>Yeniden eskiye. Alıcının artık göremediği rotalarınki (sonradan gizlenen) gösterilmez.</summary>
    Task<IReadOnlyList<NotificationResponse>> ListAsync(Guid userId, int page, int pageSize, CancellationToken ct = default);

    Task<int> CountUnreadAsync(Guid userId, CancellationToken ct = default);

    /// <summary>ids boşsa hepsi okundu sayılır.</summary>
    Task MarkReadAsync(Guid userId, IReadOnlyCollection<Guid> ids, DateTime nowUtc, CancellationToken ct = default);

    /// <summary>Varsa sahibini ve dilini günceller (telefon başka hesaba geçtiyse), yoksa ekler.</summary>
    Task SavePushTokenAsync(string token, Guid userId, string language, DateTime nowUtc, CancellationToken ct = default);

    Task DeletePushTokensAsync(IReadOnlyCollection<string> tokens, CancellationToken ct = default);

    Task<IReadOnlyList<PushTarget>> GetPushTargetsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct = default);
}

/// <summary>Telefona gidecek anlık bildirim.</summary>
public sealed record PushMessage(string Token, string Title, string Body, Guid TrailId);

/// <summary>Expo'nun push servisine gönderir. Artık geçersiz olan (uygulama silinmiş) adresleri döner.</summary>
public interface IPushSender
{
    Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<PushMessage> messages, CancellationToken ct = default);
}

/// <summary>Push gönderimini isteğin dışına (arka plana) atar: yorum kaydetmek Expo'yu beklemesin.</summary>
public interface IPushQueue
{
    void Enqueue(IReadOnlyList<PushMessage> messages);
}
