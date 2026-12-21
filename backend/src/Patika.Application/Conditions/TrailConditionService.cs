using Patika.Application.Abstractions;
using Patika.Application.Common;
using Patika.Domain.Entities;

namespace Patika.Application.Conditions;

/// <summary>POST /api/trails/{id}/conditions gövdesi. Konum isteğe bağlı: "şu an buradayım".</summary>
public sealed record ReportConditionRequest(TrailConditionType Type, string? Note, double? Latitude, double? Longitude);

public sealed record TrailConditionResponse(
    Guid Id,
    TrailConditionType Type,
    string? Note,
    string UserName,
    DateTime CreatedAt,
    DateTime ExpiresAt,
    double? Latitude,
    double? Longitude,
    bool CanDelete); // bildiren ya da rotanın sahibiysem

/// <summary>Bildirim sonucu: rota bulunamadıysa TrailNotFound, kurala uymuyorsa Errors dolu.</summary>
public sealed record ReportConditionResult(bool TrailNotFound, Dictionary<string, string[]> Errors, TrailConditionResponse? Condition)
{
    public bool Succeeded => Condition is not null;
}

public enum DeleteConditionResult { Deleted, NotFound, Forbidden }

public static class TrailConditionRules
{
    public const int MaxNoteLength = 300;

    /// <summary>Konum rotanın çizgisine en fazla bu kadar uzak olabilir: başka bir yerin uyarısı haritaya düşmesin.</summary>
    public const double MaxDistanceFromTrailMeters = 200;

    /// <summary>Bir rotada en fazla bu kadar etkin bildirim listelenir.</summary>
    public const int MaxListed = 50;

    /// <summary>
    /// Uyarı ne kadar süre görünür. Çamur ve kar birkaç günde değişir; kapanan yol ya da yıkılan köprü
    /// uzun sürer. Hâlâ öyleyse biri tekrar bildirir ve süre baştan başlar.
    /// </summary>
    public static TimeSpan Lifetime(TrailConditionType type) => type switch
    {
        TrailConditionType.Muddy => TimeSpan.FromDays(3),
        TrailConditionType.SnowIce => TimeSpan.FromDays(7),
        TrailConditionType.Other => TimeSpan.FromDays(7),
        TrailConditionType.NoWater => TimeSpan.FromDays(14),
        _ => TimeSpan.FromDays(30) // kapalı, ağaç, bitki, hasar
    };

    /// <summary>Yolu kullanılmaz yapanlar: favorisine ekleyenlere de bildirilir.</summary>
    public static bool IsSerious(TrailConditionType type) =>
        type is TrailConditionType.Closed or TrailConditionType.Damaged;

    public static Dictionary<string, string[]> Validate(ReportConditionRequest r)
    {
        var errors = new Dictionary<string, string[]>();
        if (!Enum.IsDefined(r.Type))
            errors["type"] = [Lang.Pick("Bir durum seç.", "Pick a condition.")];

        var note = Clean(r.Note);
        if (note is { Length: > MaxNoteLength })
            errors["note"] = [Lang.Pick($"Not en fazla {MaxNoteLength} karakter olabilir.", $"The note can be at most {MaxNoteLength} characters.")];
        else if (r.Type == TrailConditionType.Other && note is null)
            errors["note"] = [Lang.Pick("“Diğer” için ne olduğunu kısaca yaz.", "For “Other”, briefly describe what's wrong.")];

        if (r.Latitude is null != r.Longitude is null
            || r.Latitude is < -90 or > 90 || r.Longitude is < -180 or > 180)
            errors["location"] = [Lang.Pick("Konum geçersiz.", "Invalid location.")];

        return errors;
    }

    /// <summary>Baştaki/sondaki boşluklar silinir; boş not "not yok" sayılır.</summary>
    public static string? Clean(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();
}

public interface ITrailConditionService
{
    /// <summary>Rotanın etkin uyarıları. Rota yoksa ya da görme izni yoksa null.</summary>
    Task<IReadOnlyList<TrailConditionResponse>?> ListAsync(Guid trailId, CancellationToken ct = default);

    Task<ReportConditionResult> ReportAsync(Guid trailId, ReportConditionRequest request, CancellationToken ct = default);

    /// <summary>Bildiren ya da rotanın sahibi silebilir.</summary>
    Task<DeleteConditionResult> DeleteAsync(Guid conditionId, CancellationToken ct = default);
}

public sealed class TrailConditionService(
    ITrailConditionRepository conditions, ICurrentUser currentUser, TimeProvider clock, Notifications.INotifier notifier)
    : ITrailConditionService
{
    public async Task<IReadOnlyList<TrailConditionResponse>?> ListAsync(Guid trailId, CancellationToken ct = default)
    {
        if (await conditions.GetTrailAccessAsync(trailId, ct) is not { } access || !CanSee(access)) return null;
        return await conditions.ListActiveAsync(trailId, access.OwnerId, currentUser.UserId,
            clock.GetUtcNow().UtcDateTime, TrailConditionRules.MaxListed, ct);
    }

    public async Task<ReportConditionResult> ReportAsync(Guid trailId, ReportConditionRequest request, CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        if (await conditions.GetTrailAccessAsync(trailId, ct) is not { } access || !CanSee(access))
            return new(true, [], null);

        var errors = TrailConditionRules.Validate(request);
        if (errors.Count > 0) return new(false, errors, null);

        var location = request.Latitude is { } lat && request.Longitude is { } lon ? Geography.Point(lat, lon) : null;
        if (location is not null && !await conditions.IsNearTrailAsync(trailId, location,
                TrailConditionRules.MaxDistanceFromTrailMeters, ct))
            return new(false, new()
            {
                ["location"] = [Lang.Pick(
                    $"Rotaya {TrailConditionRules.MaxDistanceFromTrailMeters:0} m'den uzaktasın; konumsuz bildirebilirsin.",
                    $"You are more than {TrailConditionRules.MaxDistanceFromTrailMeters:0} m from the trail; you can report without a location.")]
            }, null);

        var now = clock.GetUtcNow().UtcDateTime;
        var condition = new TrailCondition
        {
            Id = Guid.NewGuid(),
            TrailId = trailId,
            UserId = userId,
            Type = request.Type,
            Note = TrailConditionRules.Clean(request.Note),
            Location = location,
            CreatedAt = now,
            ExpiresAt = now + TrailConditionRules.Lifetime(request.Type)
        };
        var id = await conditions.UpsertAsync(condition, ct);
        // Dönen id bizim ürettiğimizse yeni bildirim; aynı türü tazelemek tekrar bildirim göndermez.
        if (id == condition.Id)
            await notifier.ConditionReportedAsync(trailId, access.OwnerId, userId, request.Type, ct);

        var saved = (await conditions.ListActiveAsync(trailId, access.OwnerId, userId, now, TrailConditionRules.MaxListed, ct))
            .FirstOrDefault(c => c.Id == id);
        return new(false, [], saved);
    }

    public async Task<DeleteConditionResult> DeleteAsync(Guid conditionId, CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        var owner = await conditions.GetOwnershipAsync(conditionId, ct);
        // Gizli rotanın uyarısının var olduğu bile başkasına söylenmez.
        if (owner is null || !(owner.TrailIsPublic || owner.TrailOwnerId == userId || owner.ReporterId == userId))
            return DeleteConditionResult.NotFound;
        if (owner.ReporterId != userId && owner.TrailOwnerId != userId)
            return DeleteConditionResult.Forbidden;

        await conditions.DeleteAsync(conditionId, ct);
        return DeleteConditionResult.Deleted;
    }

    /// <summary>Gizli rotanın uyarılarını sadece sahibi görür (rotanın kendisi gibi).</summary>
    private bool CanSee(TrailAccess access) => access.IsPublic || access.OwnerId == currentUser.UserId;
}
