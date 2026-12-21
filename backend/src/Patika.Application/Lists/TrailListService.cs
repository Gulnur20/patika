using Patika.Application.Abstractions;
using Patika.Application.Common;
using Patika.Application.Trails;
using Patika.Domain.Entities;

namespace Patika.Application.Lists;

public sealed record SaveTrailListRequest(string Title, string? Description, bool IsPublic);

public sealed record TrailListSummary(
    Guid Id,
    string Title,
    string? Description,
    bool IsPublic,
    string OwnerUserName,
    int TrailCount, // bakan kişinin görebildiği rotalar
    DateTime UpdatedAt,
    bool? ContainsTrail = null); // sadece "?trailId=" ile sorulunca dolu

public sealed record TrailListDetails(TrailListSummary List, bool IsMine, IReadOnlyList<TrailSummaryResponse> Trails);

public enum ListChangeResult { Ok, NotFound, Invalid }

public sealed record ListChange(ListChangeResult Result, Dictionary<string, string[]> Errors, TrailListSummary? List = null)
{
    public static ListChange NotFound => new(ListChangeResult.NotFound, []);
    public static ListChange Invalid(string field, string message) => new(ListChangeResult.Invalid, new() { [field] = [message] });
}

public static class TrailListRules
{
    public const int MaxTitleLength = 80;
    public const int MaxDescriptionLength = 500;

    /// <summary>Kişi başına liste ve liste başına rota sınırı: ücretsiz veritabanı küçük, liste ekranı da hızlı açılsın.</summary>
    public const int MaxListsPerUser = 50;
    public const int MaxTrailsPerList = 200;

    public static Dictionary<string, string[]> Validate(SaveTrailListRequest r)
    {
        var errors = new Dictionary<string, string[]>();
        var title = Clean(r.Title);
        if (title is null)
            errors["title"] = [Lang.Pick("Listeye bir ad ver.", "Give the list a name.")];
        else if (title.Length > MaxTitleLength)
            errors["title"] = [Lang.Pick($"Ad en fazla {MaxTitleLength} karakter olabilir.", $"The name can be at most {MaxTitleLength} characters.")];
        if (Clean(r.Description) is { Length: > MaxDescriptionLength })
            errors["description"] = [Lang.Pick($"Açıklama en fazla {MaxDescriptionLength} karakter olabilir.", $"The description can be at most {MaxDescriptionLength} characters.")];
        return errors;
    }

    public static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

public interface ITrailListService
{
    /// <summary>Kendi listelerim. trailId verilirse her listede o rota var mı.</summary>
    Task<IReadOnlyList<TrailListSummary>> ListMineAsync(Guid? trailId, CancellationToken ct = default);

    /// <summary>Bir kullanıcının herkese açık listeleri; kullanıcı yoksa null.</summary>
    Task<IReadOnlyList<TrailListSummary>?> ListPublicByUserAsync(string userName, CancellationToken ct = default);

    /// <summary>Liste ve içindeki (bakanın görebildiği) rotalar. Gizli listeyi sadece sahibi görür.</summary>
    Task<TrailListDetails?> GetAsync(Guid listId, CancellationToken ct = default);

    Task<ListChange> CreateAsync(SaveTrailListRequest request, CancellationToken ct = default);
    Task<ListChange> UpdateAsync(Guid listId, SaveTrailListRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid listId, CancellationToken ct = default);

    Task<ListChange> AddTrailAsync(Guid listId, Guid trailId, CancellationToken ct = default);
    Task<bool> RemoveTrailAsync(Guid listId, Guid trailId, CancellationToken ct = default);
}

public sealed class TrailListService(
    ITrailListRepository lists, ITrailRepository trails, ICurrentUser currentUser, TimeProvider clock) : ITrailListService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<IReadOnlyList<TrailListSummary>> ListMineAsync(Guid? trailId, CancellationToken ct = default)
    {
        var me = currentUser.RequireUserId();
        return lists.ListByOwnerAsync(me, onlyPublic: false, viewerId: me, trailId, ct);
    }

    public async Task<IReadOnlyList<TrailListSummary>?> ListPublicByUserAsync(string userName, CancellationToken ct = default) =>
        await lists.FindUserIdAsync(userName, ct) is { } ownerId
            ? await lists.ListByOwnerAsync(ownerId, onlyPublic: true, currentUser.UserId, null, ct)
            : null;

    public async Task<TrailListDetails?> GetAsync(Guid listId, CancellationToken ct = default)
    {
        var list = await lists.GetAsync(listId, ct);
        if (list is null || !CanSee(list)) return null;
        var summary = await lists.GetSummaryAsync(listId, currentUser.UserId, ct);
        var items = await lists.ListTrailsAsync(listId, currentUser.UserId, TrailListRules.MaxTrailsPerList, ct);
        return new TrailListDetails(summary!, list.UserId == currentUser.UserId, items);
    }

    public async Task<ListChange> CreateAsync(SaveTrailListRequest request, CancellationToken ct = default)
    {
        var me = currentUser.RequireUserId();
        var errors = TrailListRules.Validate(request);
        if (errors.Count > 0) return new(ListChangeResult.Invalid, errors);
        if (await lists.CountByOwnerAsync(me, ct) >= TrailListRules.MaxListsPerUser)
            return ListChange.Invalid("title", Lang.Pick(
                $"En fazla {TrailListRules.MaxListsPerUser} liste oluşturabilirsin.",
                $"You can create at most {TrailListRules.MaxListsPerUser} lists."));

        var now = Now;
        var list = new TrailList
        {
            Id = Guid.NewGuid(),
            UserId = me,
            Title = TrailListRules.Clean(request.Title)!,
            Description = TrailListRules.Clean(request.Description),
            IsPublic = request.IsPublic,
            CreatedAt = now,
            UpdatedAt = now
        };
        await lists.AddAsync(list, ct);
        return new(ListChangeResult.Ok, [], await lists.GetSummaryAsync(list.Id, me, ct));
    }

    public async Task<ListChange> UpdateAsync(Guid listId, SaveTrailListRequest request, CancellationToken ct = default)
    {
        if (await OwnedAsync(listId, ct) is null) return ListChange.NotFound;
        var errors = TrailListRules.Validate(request);
        if (errors.Count > 0) return new(ListChangeResult.Invalid, errors);

        await lists.UpdateAsync(listId, TrailListRules.Clean(request.Title)!, TrailListRules.Clean(request.Description),
            request.IsPublic, Now, ct);
        return new(ListChangeResult.Ok, [], await lists.GetSummaryAsync(listId, currentUser.UserId, ct));
    }

    public async Task<bool> DeleteAsync(Guid listId, CancellationToken ct = default)
    {
        if (await OwnedAsync(listId, ct) is null) return false;
        await lists.DeleteAsync(listId, ct);
        return true;
    }

    public async Task<ListChange> AddTrailAsync(Guid listId, Guid trailId, CancellationToken ct = default)
    {
        if (await OwnedAsync(listId, ct) is null) return ListChange.NotFound;
        // Sadece görebildiğim rotalar: başkasının gizli rotası eklenemez (varlığı da söylenmez).
        if (await trails.GetAccessAsync(trailId, ct) is not { } access
            || !(access.IsPublic || access.OwnerId == currentUser.UserId))
            return ListChange.NotFound;
        if (await lists.CountItemsAsync(listId, ct) >= TrailListRules.MaxTrailsPerList)
            return ListChange.Invalid("trail", Lang.Pick(
                $"Bir listede en fazla {TrailListRules.MaxTrailsPerList} rota olabilir.",
                $"A list can hold at most {TrailListRules.MaxTrailsPerList} trails."));

        await lists.AddTrailAsync(listId, trailId, Now, ct);
        return new(ListChangeResult.Ok, []);
    }

    public async Task<bool> RemoveTrailAsync(Guid listId, Guid trailId, CancellationToken ct = default)
    {
        if (await OwnedAsync(listId, ct) is null) return false;
        await lists.RemoveTrailAsync(listId, trailId, Now, ct);
        return true;
    }

    /// <summary>Liste benimse döner; yoksa ya da başkasınınsa null (başkasının listesinin varlığı söylenmez).</summary>
    private async Task<TrailList?> OwnedAsync(Guid listId, CancellationToken ct)
    {
        var me = currentUser.RequireUserId();
        return await lists.GetAsync(listId, ct) is { } list && list.UserId == me ? list : null;
    }

    private bool CanSee(TrailList list) => list.IsPublic || list.UserId == currentUser.UserId;
}
