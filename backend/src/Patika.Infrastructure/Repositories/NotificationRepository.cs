using Microsoft.EntityFrameworkCore;
using Patika.Application.Abstractions;
using Patika.Application.Notifications;
using Patika.Domain.Entities;
using Patika.Infrastructure.Persistence;

namespace Patika.Infrastructure.Repositories;

public sealed class NotificationRepository(PatikaDbContext db) : INotificationRepository
{
    public async Task<NotificationNames?> GetNamesAsync(Guid trailId, Guid actorId, CancellationToken ct = default) =>
        await db.Trails
            .Where(t => t.Id == trailId)
            .Select(t => new NotificationNames(t.Title, db.Users.Where(u => u.Id == actorId).Select(u => u.UserName).First()))
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Guid>> GetFavoriterIdsAsync(Guid trailId, CancellationToken ct = default) =>
        await db.TrailFavorites
            .Where(f => f.TrailId == trailId && f.Trail!.IsPublic)
            .Select(f => f.UserId)
            .ToListAsync(ct);

    public async Task AddAsync(IReadOnlyList<Notification> notifications, CancellationToken ct = default)
    {
        db.Notifications.AddRange(notifications);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear(); // aynı istekte başka bir kayıt bunları tekrar kaydetmeye kalkmasın
    }

    public async Task<bool> TryMergeUnreadPhotoAsync(Guid userId, Guid trailId, Guid actorId, DateTime nowUtc,
        CancellationToken ct = default) =>
        await db.Notifications
            .Where(n => n.UserId == userId && n.TrailId == trailId && n.ActorId == actorId
                        && n.Type == NotificationType.Photo && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.Count, n => n.Count + 1)
                .SetProperty(n => n.CreatedAt, nowUtc), ct) > 0;

    // Rota sonradan gizlendiyse bildirimi sadece rotanın sahibi görmeye devam eder.
    private IQueryable<Notification> Visible(Guid userId) =>
        db.Notifications.Where(n => n.UserId == userId && (n.Trail!.IsPublic || n.Trail.UserId == userId));

    public async Task<IReadOnlyList<NotificationResponse>> ListAsync(Guid userId, int page, int pageSize,
        CancellationToken ct = default) =>
        await Visible(userId)
            .AsNoTracking()
            .OrderByDescending(n => n.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(n => new NotificationResponse(
                n.Id, n.Type, n.TrailId, n.Trail!.Title, n.Trail.UserId == userId, n.Actor!.UserName,
                n.Rating, n.ConditionType, n.Count, n.CreatedAt, n.ReadAt != null))
            .ToListAsync(ct);

    public Task<int> CountUnreadAsync(Guid userId, CancellationToken ct = default) =>
        Visible(userId).CountAsync(n => n.ReadAt == null, ct);

    public async Task MarkReadAsync(Guid userId, IReadOnlyCollection<Guid> ids, DateTime nowUtc, CancellationToken ct = default)
    {
        var unread = db.Notifications.Where(n => n.UserId == userId && n.ReadAt == null);
        if (ids.Count > 0) unread = unread.Where(n => ids.Contains(n.Id));
        await unread.ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, nowUtc), ct);
    }

    public async Task SavePushTokenAsync(string token, Guid userId, string language, DateTime nowUtc,
        CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO push_tokens (token, user_id, language, updated_at)
            VALUES ({token}, {userId}, {language}, {nowUtc})
            ON CONFLICT (token)
            DO UPDATE SET user_id = EXCLUDED.user_id, language = EXCLUDED.language, updated_at = EXCLUDED.updated_at
            """, ct);

    public async Task DeletePushTokensAsync(IReadOnlyCollection<string> tokens, CancellationToken ct = default) =>
        await db.PushTokens.Where(p => tokens.Contains(p.Token)).ExecuteDeleteAsync(ct);

    public async Task<IReadOnlyList<PushTarget>> GetPushTargetsAsync(IReadOnlyCollection<Guid> userIds,
        CancellationToken ct = default) =>
        await db.PushTokens
            .Where(p => userIds.Contains(p.UserId))
            .Select(p => new PushTarget(p.Token, p.UserId, p.Language))
            .ToListAsync(ct);
}
