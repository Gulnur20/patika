using Microsoft.EntityFrameworkCore;
using Patika.Application.Abstractions;
using Patika.Application.Common;
using Patika.Application.Elevation;
using Patika.Application.Osm;
using Patika.Application.Trails;
using Patika.Domain.Entities;
using Patika.Infrastructure.Persistence;

namespace Patika.Infrastructure.Repositories;

public sealed class TrailRepository(PatikaDbContext db) : ITrailRepository, IOsmTrailStore, IElevationStore
{
    public async Task AddAsync(Trail trail, CancellationToken ct = default)
    {
        db.Trails.Add(trail);
        await db.SaveChangesAsync(ct);
    }

    public Task<Trail?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Trails
          .AsNoTracking()
          .Include(t => t.User)
          .FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<PagedResult<TrailSummaryResponse>> ListPublicAsync(TrailListQuery query, CancellationToken ct = default) =>
        ToPageAsync(db.Trails.Where(t => t.IsPublic), query, ct);

    public Task<PagedResult<TrailSummaryResponse>> ListByOwnerAsync(Guid userId, TrailListQuery query, CancellationToken ct = default) =>
        ToPageAsync(db.Trails.Where(t => t.UserId == userId && (query.Planned == null || t.IsPlanned == query.Planned)), query, ct);

    /// <summary>Profil sayfası için: bir kullanıcının herkese açık rotaları, yeniden eskiye.</summary>
    public Task<PagedResult<TrailSummaryResponse>> ListPublicByOwnerAsync(Guid userId, TrailListQuery query, CancellationToken ct = default) =>
        ToPageAsync(db.Trails.Where(t => t.UserId == userId && t.IsPublic), query, ct);

    public async Task<PagedResult<TrailSummaryResponse>> SearchNearbyAsync(TrailNearbyQuery query, CancellationToken ct = default)
    {
        var here = Geography.Point(query.Latitude!.Value, query.Longitude!.Value);
        var radiusMeters = query.RadiusKm * 1000;

        // IsWithinDistance → PostGIS ST_DWithin. "geography" sütunlarında mesafe METRE cinsinden
        // ve sorgu start_point üzerindeki GiST indeksini kullanır: tüm tabloyu taramaz.
        var source = db.Trails.Where(t => t.IsPublic && t.StartPoint.IsWithinDistance(here, radiusMeters));

        if (query.MinLengthKm is { } minKm)
            source = source.Where(t => t.DistanceMeters >= minKm * 1000);

        if (query.MaxLengthKm is { } maxKm)
            source = source.Where(t => t.DistanceMeters <= maxKm * 1000);

        if (query.Difficulties is { Count: > 0 } difficulties)
            source = source.Where(t => difficulties.Contains(t.Difficulty));

        var total = await source.CountAsync(ct);

        var rows = await source
            .AsNoTracking()
            .Select(t => new
            {
                t.Id, t.Title, t.Difficulty, t.DistanceMeters, t.ElevationGainMeters, t.HasElevation,
                t.EstimatedMinutes, t.DurationSeconds, t.StartPoint, t.IsPublic, t.CreatedAt, t.IsPlanned,
                OwnerUserName = t.User!.UserName,
                DistanceFromYou = t.StartPoint.Distance(here) // → ST_Distance, metre
            })
            .OrderBy(r => r.DistanceFromYou)
            .ThenBy(r => r.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        var items = rows
            .Select(r => new TrailSummaryResponse(
                r.Id, r.Title, r.Difficulty, r.DistanceMeters, r.ElevationGainMeters, r.HasElevation, r.EstimatedMinutes, r.DurationSeconds,
                StartLatitude: r.StartPoint.Y,
                StartLongitude: r.StartPoint.X,
                r.IsPublic, r.OwnerUserName, r.CreatedAt,
                DistanceFromYouMeters: Math.Round(r.DistanceFromYou),
                IsPlanned: r.IsPlanned))
            .ToList();

        return new PagedResult<TrailSummaryResponse>(items, query.Page, query.PageSize, total);
    }

    public async Task<PagedResult<TrailSummaryResponse>> SearchByNameAsync(TrailNameSearchQuery query, CancellationToken ct = default)
    {
        var here = query.HasLocation ? Geography.Point(query.Latitude!.Value, query.Longitude!.Value) : null;

        // Her kelime ayrı aranır ve hepsi eşleşmeli: "gökova 14" → adında "gokova" VE "14" geçen rota,
        // kelimeler yan yana olmasa da ("Gökova Körfezi (14/25)"). Tek harfler (ör. "-") atlanır, rakamlar değil.
        var words = query.Q!.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(w => w.Length >= 2 || w.All(char.IsDigit)) // "karia 3": etap numarası tek haneli olabilir
            .Take(5)
            .DefaultIfEmpty(query.Q!);

        var source = db.Trails.Where(t => t.IsPublic);
        foreach (var word in words)
        {
            // LIKE'ın joker karakterleri (% _ \) kullanıcının yazısında düz harf sayılsın.
            var escaped = word.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");

            // İki yoldan eşleşme (ikisi de rota adının anahtarı üzerindeki trigram GIN indeksini kullanır):
            //  1) LIKE '%karı%'   → kelime, adın bir parçası ("karı" → "Karia Yolu")
            //  2) kelime <% ad     → küçük yazım hataları ("karya" → "Karia"): pg_trgm kelime benzerliği
            // Arama metni de veritabanında aynı fonksiyonla sadeleşir: C#'ta ayrı bir kural yazıp
            // PostgreSQL'inkiyle tutarsız olma riski yok.
            source = source.Where(t =>
                EF.Functions.Like(PatikaDbFunctions.SearchKey(t.Title), "%" + PatikaDbFunctions.SearchKey(escaped) + "%")
                || EF.Functions.TrigramsAreWordSimilar(PatikaDbFunctions.SearchKey(word), PatikaDbFunctions.SearchKey(t.Title)));
        }

        var total = await source.CountAsync(ct);

        var rows = await source
            .AsNoTracking()
            .Select(t => new
            {
                t.Id, t.Title, t.Difficulty, t.DistanceMeters, t.ElevationGainMeters, t.HasElevation,
                t.EstimatedMinutes, t.DurationSeconds, t.StartPoint, t.IsPublic, t.CreatedAt, t.IsPlanned,
                OwnerUserName = t.User!.UserName,
                // 0..1: 1 = aranan kelime adın içinde aynen geçiyor
                Score = EF.Functions.TrigramsWordSimilarity(PatikaDbFunctions.SearchKey(query.Q!), PatikaDbFunctions.SearchKey(t.Title)),
                DistanceFromYou = here == null ? (double?)null : t.StartPoint.Distance(here)
            })
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.DistanceFromYou) // konum yoksa hepsi null: etkisiz
            .ThenBy(r => r.Title)
            .ThenBy(r => r.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        var items = rows
            .Select(r => new TrailSummaryResponse(
                r.Id, r.Title, r.Difficulty, r.DistanceMeters, r.ElevationGainMeters, r.HasElevation, r.EstimatedMinutes, r.DurationSeconds,
                StartLatitude: r.StartPoint.Y,
                StartLongitude: r.StartPoint.X,
                r.IsPublic, r.OwnerUserName, r.CreatedAt,
                DistanceFromYouMeters: r.DistanceFromYou is { } d ? Math.Round(d) : null,
                IsPlanned: r.IsPlanned))
            .ToList();

        return new PagedResult<TrailSummaryResponse>(items, query.Page, query.PageSize, total);
    }

    /// <summary>Çok yürünen bir rotada bile birkaç sorgu: en yeni bu kadar aday yeter.</summary>
    private const int MaxRouteCandidates = 100;

    public async Task<IReadOnlyList<RouteCandidate>> ListRouteCandidatesAsync(Guid userId, Guid excludeTrailId, NetTopologySuite.Geometries.Point start,
        double startRadiusMeters, double minLengthMeters, double maxLengthMeters, CancellationToken ct = default)
    {
        // Başlangıç noktası filtresi GiST indeksini kullanır (ST_DWithin); çizgiler sadece adaylar için okunur.
        var rows = await db.Trails
            .AsNoTracking()
            .Where(t => t.UserId == userId && t.Id != excludeTrailId && !t.IsPlanned && t.DurationSeconds != null
                        && t.DistanceMeters >= minLengthMeters && t.DistanceMeters <= maxLengthMeters
                        && t.StartPoint.IsWithinDistance(start, startRadiusMeters))
            .OrderByDescending(t => t.CreatedAt)
            .Take(MaxRouteCandidates)
            .Select(t => new { t.Id, t.Path, t.DistanceMeters, t.DurationSeconds, t.CreatedAt })
            .ToListAsync(ct);
        return rows.Select(r => new RouteCandidate(r.Id, r.Path, r.DistanceMeters, r.DurationSeconds!.Value, r.CreatedAt)).ToList();
    }

    public async Task<IReadOnlyList<HeatmapWalk>> ListOwnerPathsAsync(Guid userId, CancellationToken ct = default) =>
        // Sadece iki sütun: açıklama, saatler, fotoğraflar okunmaz.
        await db.Trails
            .AsNoTracking()
            .Where(t => t.UserId == userId && !t.IsPlanned) // planlanan rotalarda henüz yürünmedi
            .OrderBy(t => t.CreatedAt)
            .Select(t => new HeatmapWalk(t.Path, t.DistanceMeters))
            .ToListAsync(ct);

    public async Task<OwnerStatsData> GetOwnerStatsAsync(Guid userId, DateTime sinceUtc, CancellationToken ct = default)
    {
        var mine = db.Trails.Where(t => t.UserId == userId && !t.IsPlanned); // planlananlarda henüz yürünmedi

        // Tüm zamanlar: tek bir SQL sorgusu (COUNT + SUM), rotaların hiçbiri belleğe gelmez.
        var allTime = await mine
            .GroupBy(_ => 1)
            .Select(g => new PeriodStats(
                g.Count(),
                g.Sum(t => t.DistanceMeters),
                g.Sum(t => t.ElevationGainMeters),
                g.Sum(t => (long?)t.DurationSeconds) ?? 0))
            .SingleOrDefaultAsync(ct) ?? PeriodStats.Empty; // tek grup var (ya da rota yoksa hiç yok)

        // Aylık grafik için son birkaç ayın sadece 4 sütunu.
        var recent = await mine
            .AsNoTracking()
            .Where(t => t.CreatedAt >= sinceUtc)
            .Select(t => new TrailStatRow(t.CreatedAt, t.DistanceMeters, t.ElevationGainMeters, t.DurationSeconds))
            .ToListAsync(ct);

        var longest = (await ToSummariesAsync(
            mine.OrderByDescending(t => t.DistanceMeters).ThenBy(t => t.Id).Take(1), ct)).FirstOrDefault();

        return new OwnerStatsData(allTime, recent, longest);
    }

    public async Task<OwnerYearData> GetOwnerYearDataAsync(Guid userId, DateTime previousStartUtc, DateTime startUtc,
        DateTime endUtc, CancellationToken ct = default)
    {
        var mine = db.Trails.Where(t => t.UserId == userId && !t.IsPlanned);

        var rows = await mine
            .AsNoTracking()
            .Where(t => t.CreatedAt >= previousStartUtc && t.CreatedAt < endUtc)
            .Select(t => new TrailStatRow(t.CreatedAt, t.DistanceMeters, t.ElevationGainMeters, t.DurationSeconds))
            .ToListAsync(ct);

        var year = mine.Where(t => t.CreatedAt >= startUtc && t.CreatedAt < endUtc);
        var longest = (await ToSummariesAsync(
            year.OrderByDescending(t => t.DistanceMeters).ThenBy(t => t.Id).Take(1), ct)).FirstOrDefault();
        var highest = (await ToSummariesAsync(
            year.Where(t => t.ElevationGainMeters > 0).OrderByDescending(t => t.ElevationGainMeters).ThenBy(t => t.Id).Take(1),
            ct)).FirstOrDefault();

        return new OwnerYearData(rows, longest, highest);
    }

    public async Task<IReadOnlyList<PaceWalk>> ListRecentPacesAsync(Guid userId, int minEstimatedMinutes, int take,
        CancellationToken ct = default) =>
        await db.Trails
            .AsNoTracking()
            .Where(t => t.UserId == userId && !t.IsPlanned && t.DurationSeconds != null && t.EstimatedMinutes >= minEstimatedMinutes)
            .OrderByDescending(t => t.CreatedAt)
            .Take(take)
            .Select(t => new PaceWalk(t.DurationSeconds!.Value, t.EstimatedMinutes))
            .ToListAsync(ct);

    public async Task<bool> DeleteOwnedAsync(Guid id, Guid userId, CancellationToken ct = default) =>
        // Sahiplik kontrolü sorgunun içinde: "DELETE ... WHERE id = @id AND user_id = @userId".
        await db.Trails.Where(t => t.Id == id && t.UserId == userId).ExecuteDeleteAsync(ct) > 0;

    public async Task<bool> UpdateOwnedDetailsAsync(Guid id, Guid userId, TrailDetailsUpdate update, CancellationToken ct = default) =>
        // Tek sorgu: "UPDATE trails SET ... WHERE id = @id AND user_id = @userId". Rotayı önce okumaya gerek yok.
        await db.Trails
            .Where(t => t.Id == id && t.UserId == userId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.Title, update.Title)
                .SetProperty(t => t.Description, update.Description)
                .SetProperty(t => t.Difficulty, update.Difficulty)
                .SetProperty(t => t.IsPublic, update.IsPublic), ct) > 0;

    public async Task<HashSet<long>> GetExistingOsmIdsAsync(IReadOnlyCollection<long> osmIds, CancellationToken ct = default) =>
        (await db.Trails
            .Where(t => t.OsmId != null && osmIds.Contains(t.OsmId.Value)) // → WHERE osm_id = ANY(@ids)
            .Select(t => t.OsmId!.Value)
            .ToListAsync(ct))
        .ToHashSet();

    public async Task<IReadOnlyList<Trail>> GetOsmTrailsWithoutElevationAsync(int limit, CancellationToken ct = default) =>
        // Takip ediliyor (AsNoTracking yok): değişiklikler UpdateAsync'te kaydedilecek.
        await db.Trails
            .Where(t => t.OsmId != null && !t.HasElevation)
            .OrderBy(t => t.OsmId).ThenBy(t => t.OsmStage)
            .Take(limit)
            .ToListAsync(ct);

    public async Task UpdateAsync(Trail trail, CancellationToken ct = default)
    {
        db.Trails.Update(trail);
        await db.SaveChangesAsync(ct);
    }

    public async Task AddRangeAsync(IReadOnlyCollection<Trail> trails, CancellationToken ct = default)
    {
        db.Trails.AddRange(trails);
        await db.SaveChangesAsync(ct); // EF hepsini tek işlemde (transaction) yazar: ya hepsi ya hiçbiri
    }

    public Task<TrailAccess?> GetAccessAsync(Guid id, CancellationToken ct = default) =>
        db.Trails
          .Where(t => t.Id == id)
          .Select(t => new TrailAccess(t.UserId, t.IsPublic))
          .FirstOrDefaultAsync(ct);

    public async Task<TrailStart?> GetStartAsync(Guid id, CancellationToken ct = default)
    {
        var row = await db.Trails
            .Where(t => t.Id == id)
            .Select(t => new { t.UserId, t.IsPublic, t.StartPoint })
            .FirstOrDefaultAsync(ct);
        return row is null ? null : new TrailStart(new TrailAccess(row.UserId, row.IsPublic), row.StartPoint.Y, row.StartPoint.X);
    }

    public Task<bool> IsFavoriteAsync(Guid trailId, Guid userId, CancellationToken ct = default) =>
        db.TrailFavorites.AnyAsync(f => f.TrailId == trailId && f.UserId == userId, ct);

    public async Task AddFavoriteAsync(Guid trailId, Guid userId, DateTime nowUtc, CancellationToken ct = default)
    {
        // "Varsa dokunma": aynı anda iki istek gelse bile (çift dokunma) hata vermez, tek kayıt kalır.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO trail_favorites (user_id, trail_id, created_at) VALUES ({userId}, {trailId}, {nowUtc}) ON CONFLICT DO NOTHING",
            ct);
    }

    public async Task RemoveFavoriteAsync(Guid trailId, Guid userId, CancellationToken ct = default) =>
        await db.TrailFavorites.Where(f => f.TrailId == trailId && f.UserId == userId).ExecuteDeleteAsync(ct);

    public async Task<PagedResult<TrailSummaryResponse>> ListFavoritesAsync(Guid userId, TrailListQuery query, CancellationToken ct = default)
    {
        var mine = db.TrailFavorites.Where(f => f.UserId == userId && (f.Trail!.IsPublic || f.Trail.UserId == userId));
        var total = await mine.CountAsync(ct);

        var items = await ToSummariesAsync(mine
            .OrderByDescending(f => f.CreatedAt)
            .ThenBy(f => f.TrailId)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(f => f.Trail!), ct);

        return new PagedResult<TrailSummaryResponse>(items, query.Page, query.PageSize, total);
    }

    private static async Task<PagedResult<TrailSummaryResponse>> ToPageAsync(
        IQueryable<Trail> source, TrailListQuery query, CancellationToken ct)
    {
        var total = await source.CountAsync(ct);

        var items = await ToSummariesAsync(source
            .OrderByDescending(t => t.CreatedAt)
            .ThenBy(t => t.Id) // aynı anda oluşturulanlar sayfalar arasında karışmasın
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize), ct);

        return new PagedResult<TrailSummaryResponse>(items, query.Page, query.PageSize, total);
    }

    /// <summary>
    /// Sadece listede gereken sütunları çekiyoruz. "path" sütunu (binlerce nokta) hiç okunmuyor.
    /// Sıralama/sayfalama çağıran tarafından önceden uygulanmış olmalı.
    /// </summary>
    internal static async Task<List<TrailSummaryResponse>> ToSummariesAsync(IQueryable<Trail> source, CancellationToken ct)
    {
        var rows = await source
            .AsNoTracking()
            .Select(t => new
            {
                t.Id, t.Title, t.Difficulty, t.DistanceMeters, t.ElevationGainMeters, t.HasElevation,
                t.EstimatedMinutes, t.DurationSeconds, t.StartPoint, t.IsPublic, t.CreatedAt, t.IsPlanned,
                OwnerUserName = t.User!.UserName
            })
            .ToListAsync(ct);

        return rows
            .Select(r => new TrailSummaryResponse(
                r.Id, r.Title, r.Difficulty, r.DistanceMeters, r.ElevationGainMeters, r.HasElevation, r.EstimatedMinutes, r.DurationSeconds,
                StartLatitude: r.StartPoint.Y,
                StartLongitude: r.StartPoint.X,
                r.IsPublic, r.OwnerUserName, r.CreatedAt,
                IsPlanned: r.IsPlanned))
            .ToList();
    }
}
