using Patika.Application.Abstractions;
using Patika.Application.Common;
using Patika.Application.Notifications;
using Patika.Application.Trails;

namespace Patika.Application.Reviews;

/// <summary>PUT /api/trails/{id}/review gövdesi. Metin isteğe bağlı: sadece yıldız da verilebilir.</summary>
public sealed record SaveReviewRequest(int Rating, string? Text);

public sealed record TrailReviewResponse(
    Guid Id,
    string UserName,
    int Rating,
    string? Text,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool IsMine);

/// <summary>Rotanın yorumları: özet, bir sayfa liste ve giriş yapanın kendi yorumu (formu doldurmak için).</summary>
public sealed record TrailReviewsResponse(
    double? AverageRating, // hiç yorum yoksa null
    int ReviewCount,
    TrailReviewResponse? MyReview,
    IReadOnlyList<TrailReviewResponse> Items,
    int Page,
    int PageSize);

/// <summary>Kaydetme sonucu: rota bulunamadıysa TrailNotFound, kurala uymuyorsa Errors dolu.</summary>
public sealed record SaveReviewResult(bool TrailNotFound, Dictionary<string, string[]> Errors)
{
    public bool Succeeded => !TrailNotFound && Errors.Count == 0;
}

public static class TrailReviewValidator
{
    public const int MaxTextLength = 1000;

    public static Dictionary<string, string[]> Validate(SaveReviewRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.Rating is < 1 or > 5)
            errors["rating"] = [Lang.Pick("Puan 1 ile 5 arasında olmalı.", "Rating must be between 1 and 5.")];
        if (Clean(request.Text) is { Length: > MaxTextLength })
            errors["text"] = [Lang.Pick($"Yorum en fazla {MaxTextLength} karakter olabilir.", $"A review can be at most {MaxTextLength} characters.")];
        return errors;
    }

    /// <summary>Baştaki/sondaki boşluklar silinir; boş yorum "metin yok" sayılır.</summary>
    public static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

public interface ITrailReviewService
{
    /// <summary>Rotanın yorumları. Rota yoksa ya da görme izni yoksa null.</summary>
    Task<TrailReviewsResponse?> ListAsync(Guid trailId, int page, int pageSize, CancellationToken ct = default);

    /// <summary>Giriş yapan kullanıcının yorumunu ekler ya da günceller.</summary>
    Task<SaveReviewResult> SaveMineAsync(Guid trailId, SaveReviewRequest request, CancellationToken ct = default);

    /// <summary>Giriş yapan kullanıcının yorumunu siler. Rota görünmüyorsa false.</summary>
    Task<bool> DeleteMineAsync(Guid trailId, CancellationToken ct = default);
}

public sealed class TrailReviewService(
    ITrailReviewRepository reviews, ICurrentUser currentUser, TimeProvider clock, INotifier notifier)
    : ITrailReviewService
{
    public async Task<TrailReviewsResponse?> ListAsync(Guid trailId, int page, int pageSize, CancellationToken ct = default)
    {
        if (!await CanSeeAsync(trailId, ct)) return null;
        var query = new TrailListQuery(page, pageSize).Normalize();
        return await reviews.ListAsync(trailId, currentUser.UserId, query.Page, query.PageSize, ct);
    }

    public async Task<SaveReviewResult> SaveMineAsync(Guid trailId, SaveReviewRequest request, CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        var access = await reviews.GetTrailAccessAsync(trailId, ct);
        if (access is null || !CanSee(access)) return new SaveReviewResult(true, []);

        var errors = TrailReviewValidator.Validate(request);
        // Kendi rotasına 5 yıldız vermek ortalamayı anlamsız kılar.
        if (access.OwnerId == userId)
            errors["rating"] = [Lang.Pick("Kendi rotanı değerlendiremezsin.", "You cannot review your own trail.")];
        if (errors.Count > 0) return new SaveReviewResult(false, errors);

        var isNew = await reviews.UpsertAsync(trailId, userId, request.Rating, TrailReviewValidator.Clean(request.Text),
            clock.GetUtcNow().UtcDateTime, ct);
        if (isNew) await notifier.ReviewAddedAsync(trailId, access.OwnerId, userId, request.Rating, ct);
        return new SaveReviewResult(false, []);
    }

    public async Task<bool> DeleteMineAsync(Guid trailId, CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        // Rota sonradan gizlendiyse de kendi yorumunu silebilsin: sadece rotanın var olması yeter.
        if (await reviews.GetTrailAccessAsync(trailId, ct) is null) return false;
        await reviews.DeleteAsync(trailId, userId, ct);
        return true;
    }

    private async Task<bool> CanSeeAsync(Guid trailId, CancellationToken ct) =>
        await reviews.GetTrailAccessAsync(trailId, ct) is { } access && CanSee(access);

    /// <summary>Gizli rotanın yorumlarını sadece sahibi görür (rotanın kendisi gibi).</summary>
    private bool CanSee(TrailAccess access) => access.IsPublic || access.OwnerId == currentUser.UserId;
}
