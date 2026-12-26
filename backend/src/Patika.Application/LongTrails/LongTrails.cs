using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Patika.Application.Abstractions;
using Patika.Domain.Enums;

namespace Patika.Application.LongTrails;

/// <summary>OpenStreetMap'ten gelen bir rota/etap, çizgisi olmadan (liste hafif kalsın).</summary>
public sealed record OsmStageRow(
    Guid Id, long OsmId, int OsmStage, string Title, Difficulty Difficulty,
    double DistanceMeters, double ElevationGainMeters, bool HasElevation, int EstimatedMinutes);

/// <summary>GET /api/long-trails: bir parkurun özeti. Giriş yapılmamışsa yürünenler 0.</summary>
public sealed record LongTrailSummary(
    string Key, string Name, int StageCount, int WalkedStageCount,
    double DistanceMeters, double WalkedDistanceMeters, double ElevationGainMeters);

/// <summary>
/// Parkurun bir etabı. Number: kaçıncı etap. Part: 20 km'den uzun etap ikiye bölündüyse "1/2".
/// Label: "Kavaklıdere – Nazarköy" (etabın kendi adı varsa).
/// </summary>
public sealed record LongTrailStage(
    Guid TrailId, int Number, string? Part, string? Label, string Title, Difficulty Difficulty,
    double DistanceMeters, double ElevationGainMeters, bool HasElevation, int EstimatedMinutes, DateTime? WalkedAt);

public sealed record LongTrailDetails(LongTrailSummary Trail, IReadOnlyList<LongTrailStage> Stages);

/// <summary>
/// Ayrı ayrı kayıtlı etaplardan parkurları çıkarır. Etaplar iki yoldan gelir: OSM'deki tek uzun rotayı biz
/// bölmüşüzdür ("Likya Yolu (3/65)") ya da OSM'de her etap ayrı rotadır ("Efeler Yolu 3. etap: ...", "ST603 ...").
/// </summary>
public static partial class LongTrailGrouper
{
    /// <summary>Bundan kısası günlük bir rota, "uzun parkur" değil.</summary>
    public const int MinStages = 3;
    public const double MinDistanceMeters = 30_000;

    private sealed record Parsed(string Name, int? Number, string? Label, string? Part, OsmStageRow Row);

    public static IReadOnlyList<LongTrailDetails> Group(
        IEnumerable<OsmStageRow> rows, IReadOnlyDictionary<Guid, DateTime>? walked = null) =>
        rows.Select(Parse)
            .GroupBy(p => KeyOf(p.Name))
            .Select(g => Build(g.Key, g.ToList(), walked))
            .Where(t => t.Trail.StageCount >= MinStages && t.Trail.DistanceMeters >= MinDistanceMeters)
            .OrderByDescending(t => t.Trail.DistanceMeters)
            .ToList();

    private static LongTrailDetails Build(string key, List<Parsed> parts, IReadOnlyDictionary<Guid, DateTime>? walked)
    {
        var ordered = parts.OrderBy(p => p.Number).ThenBy(p => p.Row.OsmId).ThenBy(p => p.Row.OsmStage).ToList();
        var stages = ordered.Select((p, i) => new LongTrailStage(
            p.Row.Id, p.Number ?? i + 1, p.Number is null ? null : p.Part, p.Label, p.Row.Title, p.Row.Difficulty,
            p.Row.DistanceMeters, p.Row.ElevationGainMeters, p.Row.HasElevation, p.Row.EstimatedMinutes,
            walked is not null && walked.TryGetValue(p.Row.Id, out var at) ? at : null)).ToList();

        // İkiye bölünmüş etap tek etap sayılır; bitmesi için iki parçası da yürünmeli.
        var byNumber = stages.GroupBy(s => s.Number).ToList();
        return new LongTrailDetails(
            new LongTrailSummary(key, ordered[0].Name, byNumber.Count, byNumber.Count(g => g.All(s => s.WalkedAt is not null)),
                stages.Sum(s => s.DistanceMeters),
                stages.Where(s => s.WalkedAt is not null).Sum(s => s.DistanceMeters),
                stages.Sum(s => s.ElevationGainMeters)),
            stages);
    }

    private static Parsed Parse(OsmStageRow row)
    {
        var suffix = PartSuffix().Match(row.Title);
        var title = suffix.Success ? row.Title[..suffix.Index] : row.Title;
        var part = suffix.Success ? suffix.Groups[1].Value : null;

        if (EfelerStage().Match(title) is { Success: true } efeler)
            return new Parsed("Efeler Yolu", int.Parse(efeler.Groups[1].Value, CultureInfo.InvariantCulture), efeler.Groups[2].Value, part, row);
        // Sultans Trail'in Edirne–İstanbul etapları OSM'de sadece kodla: "ST603 Süloglu - Kiklareli".
        if (SultansStage().Match(title) is { Success: true } sultans)
            return new Parsed("Sultans Trail", int.Parse(sultans.Groups[1].Value, CultureInfo.InvariantCulture), sultans.Groups[2].Value, part, row);
        return new Parsed(title, null, null, part, row);
    }

    /// <summary>Adresteki kısa ad: "İç Karia Yolu" → "ic-karia-yolu".</summary>
    public static string KeyOf(string name)
    {
        var key = new StringBuilder(name.Length);
        foreach (var c in name.Replace('ı', 'i').Replace('İ', 'I').Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue; // ğ → g + işaret
            if (char.IsAsciiLetterOrDigit(c)) key.Append(c);
            else if (key.Length > 0 && key[^1] != '-') key.Append('-');
        }
        return key.ToString().TrimEnd('-');
    }

    [GeneratedRegex(@" \((\d+/\d+)\)$")] private static partial Regex PartSuffix();
    [GeneratedRegex(@"^Efeler Yolu (\d{1,3})\. etap: (.+)$")] private static partial Regex EfelerStage();
    [GeneratedRegex(@"^ST6(\d\d) (.+)$")] private static partial Regex SultansStage();
}

public interface ILongTrailRepository
{
    /// <summary>OpenStreetMap'ten gelen herkese açık rotalar (çizgileri hariç).</summary>
    Task<IReadOnlyList<OsmStageRow>> ListOsmStagesAsync(CancellationToken ct = default);

    /// <summary>Kullanıcının yürüdüğü rotalar ve ne zaman yürüdüğü.</summary>
    Task<IReadOnlyDictionary<Guid, DateTime>> ListWalkedAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Elle işaretler; zaten işaretliyse dokunmaz. Rota OpenStreetMap'ten değilse ya da yoksa false.</summary>
    Task<bool> MarkAsync(Guid userId, Guid trailId, DateTime walkedAtUtc, CancellationToken ct = default);

    Task UnmarkAsync(Guid userId, Guid trailId, CancellationToken ct = default);

    /// <summary>
    /// Kaydedilen yürüyüşün baştan sona geçtiği rotaları işaretler ve yeni işaretlenenlerin adlarını döner.
    /// Hesap yapılamazsa boş döner: yürüyüş zaten kaydedildi, telefona hata gitmesin.
    /// </summary>
    Task<IReadOnlyList<string>> MarkCoveredByWalkAsync(Guid userId, Guid walkId, DateTime walkedAtUtc, CancellationToken ct = default);
}

public interface ILongTrailService
{
    Task<IReadOnlyList<LongTrailSummary>> ListAsync(CancellationToken ct = default);
    Task<LongTrailDetails?> GetAsync(string key, CancellationToken ct = default);
    Task<bool> SetWalkedAsync(Guid trailId, bool walked, CancellationToken ct = default);
}

public sealed class LongTrailService(ILongTrailRepository repository, ICurrentUser currentUser, TimeProvider clock) : ILongTrailService
{
    public async Task<IReadOnlyList<LongTrailSummary>> ListAsync(CancellationToken ct = default) =>
        (await GroupAsync(ct)).Select(t => t.Trail).ToList();

    public async Task<LongTrailDetails?> GetAsync(string key, CancellationToken ct = default) =>
        (await GroupAsync(ct)).FirstOrDefault(t => t.Trail.Key == key);

    public async Task<bool> SetWalkedAsync(Guid trailId, bool walked, CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        if (walked) return await repository.MarkAsync(userId, trailId, clock.GetUtcNow().UtcDateTime, ct);
        await repository.UnmarkAsync(userId, trailId, ct);
        return true;
    }

    private async Task<IReadOnlyList<LongTrailDetails>> GroupAsync(CancellationToken ct)
    {
        var walked = currentUser.UserId is { } id ? await repository.ListWalkedAsync(id, ct) : null;
        return LongTrailGrouper.Group(await repository.ListOsmStagesAsync(ct), walked);
    }
}
