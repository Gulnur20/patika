using NetTopologySuite.Geometries;
using Patika.Application.Abstractions;
using Patika.Application.Common;
using Patika.Application.LongTrails;
using Patika.Domain.Entities;

namespace Patika.Application.Trails;

public interface ITrailService
{
    Task<TrailDetailsResponse> CreateAsync(CreateTrailRequest request, CancellationToken ct = default);

    /// <summary>Haritada çizilmiş (yürünmemiş) rotayı kaydeder. Noktalar TrailPlanner'dan gelir.</summary>
    Task<TrailDetailsResponse> CreatePlannedAsync(CreateTrailRequest request, CancellationToken ct = default);
    Task<TrailDetailsResponse?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<TrailFeature?> GetPathAsync(Guid id, CancellationToken ct = default);

    /// <summary>Rotanın GPX dosyası (başka uygulamalarda açmak için). Görme izni yoksa null.</summary>
    Task<GpxFile?> GetGpxAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<TrailSummaryResponse>> ListPublicAsync(TrailListQuery query, CancellationToken ct = default);
    Task<PagedResult<TrailSummaryResponse>> ListMineAsync(TrailListQuery query, CancellationToken ct = default);
    Task<PagedResult<TrailSummaryResponse>> SearchNearbyAsync(TrailNearbyQuery query, CancellationToken ct = default);
    Task<PagedResult<TrailSummaryResponse>> SearchByNameAsync(TrailNameSearchQuery query, CancellationToken ct = default);

    /// <summary>"Bu ay 42 km yürüdün": giriş yapan kullanıcının istatistikleri, kendi saat dilimine göre.</summary>
    Task<TrailStatsResponse> GetMyStatsAsync(TimeZoneInfo timeZone, CancellationToken ct = default);

    /// <summary>
    /// "2026'da 340 km yürüdün": bir yılın özeti, kullanıcının saat dilimine göre. year verilmezse bu yıl.
    /// Yıl geçersizse (gelecek ya da 2000'den önce) null.
    /// </summary>
    Task<YearReviewResponse?> GetMyYearAsync(int? year, TimeZoneInfo timeZone, CancellationToken ct = default);

    /// <summary>Kişisel hız katsayısı: tahmini süreleri giriş yapan kullanıcıya göre düzeltmek için.</summary>
    Task<PersonalPaceResponse> GetMyPaceAsync(CancellationToken ct = default);

    /// <summary>
    /// Kendi yürüyüşümü aynı rotadaki önceki yürüyüşlerimle karşılaştırır. Rota yoksa, başkasınınsa,
    /// planlanmışsa ya da süresi bilinmiyorsa null.
    /// </summary>
    Task<TrailRecordResponse?> GetMyRecordAsync(Guid id, CancellationToken ct = default);

    /// <summary>"Nerelerde yürüdüm?": giriş yapan kullanıcının bütün yürüyüşlerinin çizgileri.</summary>
    Task<TrailHeatmapResponse> GetMyHeatmapAsync(CancellationToken ct = default);

    /// <summary>Kendi rotasını siler. Rota yoksa ya da başkasınınsa false.</summary>
    Task<bool> DeleteMineAsync(Guid id, CancellationToken ct = default);

    /// <summary>Kendi rotasının adını, açıklamasını, zorluğunu, gizliliğini değiştirir. Rota yoksa ya da başkasınınsa null.</summary>
    Task<TrailDetailsResponse?> UpdateMineAsync(Guid id, UpdateTrailRequest request, CancellationToken ct = default);

    /// <summary>Favorilere ekler (true) ya da çıkarır (false). Rota yoksa ya da görme izni yoksa false.</summary>
    Task<bool> SetFavoriteAsync(Guid id, bool favorite, CancellationToken ct = default);

    Task<PagedResult<TrailSummaryResponse>> ListMyFavoritesAsync(TrailListQuery query, CancellationToken ct = default);

    /// <summary>Başka bir uygulamanın GPX dosyasını giriş yapan kullanıcının rotası olarak kaydeder.</summary>
    Task<GpxImportResult> ImportGpxAsync(Stream gpx, bool isPublic, string? fileName, CancellationToken ct = default);
}

/// <summary>Başarılıysa Trail dolu; değilse Errors (alan adı → mesajlar).</summary>
public sealed record GpxImportResult(TrailDetailsResponse? Trail, Dictionary<string, string[]> Errors);

public sealed class TrailService(ITrailRepository trails, ILongTrailRepository longTrails, ICurrentUser currentUser, TimeProvider clock) : ITrailService
{
    private static readonly GeometryFactory Geo = Geography.Factory;

    public Task<TrailDetailsResponse> CreateAsync(CreateTrailRequest request, CancellationToken ct = default) =>
        CreateCoreAsync(request, isPlanned: false, ct);

    public Task<TrailDetailsResponse> CreatePlannedAsync(CreateTrailRequest request, CancellationToken ct = default) =>
        CreateCoreAsync(request, isPlanned: true, ct);

    private async Task<TrailDetailsResponse> CreateCoreAsync(CreateTrailRequest request, bool isPlanned, CancellationToken ct)
    {
        var points = request.Points;
        var metrics = TrailMetricsCalculator.Calculate(points);

        var elevations = FillMissingElevations(points);
        var coordinates = points
            .Select((p, i) => new CoordinateZ(p.Longitude, p.Latitude, elevations?[i] ?? 0))
            .ToArray<Coordinate>();

        var trail = new Trail
        {
            Id = Guid.NewGuid(),
            UserId = currentUser.RequireUserId(),
            Title = request.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            // Kullanıcı zorluk seçmediyse sunucunun önerisini kullan.
            Difficulty = request.Difficulty ?? metrics.SuggestedDifficulty,
            DistanceMeters = metrics.DistanceMeters,
            ElevationGainMeters = metrics.ElevationGainMeters,
            DurationSeconds = metrics.DurationSeconds,
            EstimatedMinutes = metrics.EstimatedMinutes,
            Path = Geo.CreateLineString(coordinates),
            HasElevation = elevations is not null,
            PointTimes = PointTimesOf(points),
            StartPoint = Geography.Point(points[0].Latitude, points[0].Longitude),
            IsPublic = request.IsPublic,
            IsPlanned = isPlanned,
            CreatedAt = WalkedAtUtc(points, clock.GetUtcNow().UtcDateTime)
        };

        await trails.AddAsync(trail, ct);

        // Gerçekten yürünmüşse (saatleri var) geçtiği parkur etaplarını "yürüdüm" diye işaretle.
        var completed = isPlanned || trail.DurationSeconds is null
            ? []
            : await longTrails.MarkCoveredByWalkAsync(trail.UserId, trail.Id, trail.CreatedAt, ct);

        var saved = await trails.GetByIdAsync(trail.Id, ct);
        return ToResponse(saved ?? trail) with { CompletedStages = completed };
    }

    public async Task<TrailDetailsResponse?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await GetVisibleAsync(id, ct) is { } trail ? ToResponse(trail) with { IsFavorite = await IsFavoriteAsync(id, ct) } : null;

    public async Task<TrailFeature?> GetPathAsync(Guid id, CancellationToken ct = default) =>
        await GetVisibleAsync(id, ct) is { } trail ? TrailGeoJsonMapper.ToFeature(trail) : null;

    public async Task<GpxFile?> GetGpxAsync(Guid id, CancellationToken ct = default) =>
        await GetVisibleAsync(id, ct) is { } trail ? TrailGpxWriter.Write(trail) : null;

    public Task<PagedResult<TrailSummaryResponse>> ListPublicAsync(TrailListQuery query, CancellationToken ct = default) =>
        trails.ListPublicAsync(query.Normalize(), ct);

    public Task<PagedResult<TrailSummaryResponse>> ListMineAsync(TrailListQuery query, CancellationToken ct = default) =>
        trails.ListByOwnerAsync(currentUser.RequireUserId(), query.Normalize(), ct);

    public Task<PagedResult<TrailSummaryResponse>> SearchNearbyAsync(TrailNearbyQuery query, CancellationToken ct = default) =>
        trails.SearchNearbyAsync(query.Normalize(), ct);

    public Task<PagedResult<TrailSummaryResponse>> SearchByNameAsync(TrailNameSearchQuery query, CancellationToken ct = default) =>
        trails.SearchByNameAsync(query.Normalize(), ct);

    public async Task<TrailStatsResponse> GetMyStatsAsync(TimeZoneInfo timeZone, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var since = TrailStatsCalculator.WindowStartUtc(now, timeZone);
        var data = await trails.GetOwnerStatsAsync(currentUser.RequireUserId(), since, ct);
        return TrailStatsCalculator.Build(data, now, timeZone);
    }

    public async Task<YearReviewResponse?> GetMyYearAsync(int? year, TimeZoneInfo timeZone, CancellationToken ct = default)
    {
        var current = YearReviewCalculator.CurrentYear(clock.GetUtcNow().UtcDateTime, timeZone);
        var y = year ?? current;
        if (y < YearReviewCalculator.FirstYear || y > current) return null;

        var (start, end) = YearReviewCalculator.YearRange(y, timeZone);
        var (previousStart, _) = YearReviewCalculator.YearRange(y - 1, timeZone);
        var data = await trails.GetOwnerYearDataAsync(currentUser.RequireUserId(), previousStart, start, end, ct);
        return YearReviewCalculator.Build(y, data, timeZone);
    }

    public async Task<PersonalPaceResponse> GetMyPaceAsync(CancellationToken ct = default) =>
        PersonalPace.Calculate(await trails.ListRecentPacesAsync(
            currentUser.RequireUserId(), PersonalPace.MinEstimatedMinutes, PersonalPace.RecentWalks, ct));

    public async Task<TrailRecordResponse?> GetMyRecordAsync(Guid id, CancellationToken ct = default)
    {
        var me = currentUser.RequireUserId();
        var trail = await trails.GetByIdAsync(id, ct);
        if (trail is null || trail.UserId != me || trail.IsPlanned || trail.DurationSeconds is not { } duration) return null;

        var length = trail.DistanceMeters;
        var candidates = await trails.ListRouteCandidatesAsync(me, id, trail.StartPoint, RouteMatcher.EndpointToleranceMeters,
            length * (1 - RouteMatcher.LengthTolerance), length * (1 + RouteMatcher.LengthTolerance), ct);
        var sameRoute = candidates
            .Where(c => RouteMatcher.IsSameRoute(trail.Path, length, c.Path, c.DistanceMeters))
            .Select(c => new RecordWalk(c.TrailId, c.WalkedAt, c.DurationSeconds))
            .ToList();
        return TrailRecordBuilder.Build(new RecordWalk(trail.Id, trail.CreatedAt, duration), sameRoute);
    }

    public async Task<TrailHeatmapResponse> GetMyHeatmapAsync(CancellationToken ct = default) =>
        TrailHeatmapBuilder.Build(await trails.ListOwnerPathsAsync(currentUser.RequireUserId(), ct));

    public Task<bool> DeleteMineAsync(Guid id, CancellationToken ct = default) =>
        trails.DeleteOwnedAsync(id, currentUser.RequireUserId(), ct);

    public async Task<TrailDetailsResponse?> UpdateMineAsync(Guid id, UpdateTrailRequest request, CancellationToken ct = default)
    {
        var update = new TrailDetailsUpdate(
            request.Title.Trim(),
            string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            request.Difficulty,
            request.IsPublic);

        if (!await trails.UpdateOwnedDetailsAsync(id, currentUser.RequireUserId(), update, ct))
            return null;

        return await trails.GetByIdAsync(id, ct) is { } trail
            ? ToResponse(trail) with { IsFavorite = await IsFavoriteAsync(id, ct) }
            : null;
    }

    public async Task<bool> SetFavoriteAsync(Guid id, bool favorite, CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        if (!favorite)
        {
            // Rota sonradan gizlendiyse de favoriden çıkarılabilsin; çıkarmak kimseye bir şey göstermez.
            await trails.RemoveFavoriteAsync(id, userId, ct);
            return true;
        }

        var access = await trails.GetAccessAsync(id, ct);
        if (access is null || (!access.IsPublic && access.OwnerId != userId)) return false;

        await trails.AddFavoriteAsync(id, userId, clock.GetUtcNow().UtcDateTime, ct);
        return true;
    }

    public Task<PagedResult<TrailSummaryResponse>> ListMyFavoritesAsync(TrailListQuery query, CancellationToken ct = default) =>
        trails.ListFavoritesAsync(currentUser.RequireUserId(), query.Normalize(), ct);

    private async Task<bool> IsFavoriteAsync(Guid trailId, CancellationToken ct) =>
        currentUser.UserId is { } userId && await trails.IsFavoriteAsync(trailId, userId, ct);

    public async Task<GpxImportResult> ImportGpxAsync(Stream gpx, bool isPublic, string? fileName, CancellationToken ct = default)
    {
        ParsedGpx parsed;
        try
        {
            parsed = GpxReader.Read(gpx);
        }
        catch (FormatException e)
        {
            return new GpxImportResult(null, new() { ["gpx"] = [e.Message] });
        }

        // Ad: dosyanın içindeki ad, yoksa dosya adı ("sabah-yuruyusu.gpx" → "sabah-yuruyusu").
        var fromFileName = Path.GetFileNameWithoutExtension(fileName ?? "").Trim();
        var title = parsed.Name ?? (fromFileName.Length > 0 ? fromFileName : Lang.Pick("İçe aktarılan rota", "Imported trail"));
        var request = new CreateTrailRequest(
            Truncate(title, CreateTrailValidator.MaxTitleLength),
            parsed.Description is { } d ? Truncate(d, CreateTrailValidator.MaxDescriptionLength) : null,
            Difficulty: null, // sunucu noktalardan önerir
            isPublic,
            Thin(parsed.Points, CreateTrailValidator.MaxPoints));

        var errors = CreateTrailValidator.Validate(request);
        if (errors.Count > 0) return new GpxImportResult(null, errors);

        return new GpxImportResult(await CreateAsync(request, ct), []);
    }

    /// <summary>
    /// Rotanın tarihi: yürüyüşün başladığı an (noktalardaki en erken saat). Saat yoksa ya da
    /// gelecekteyse kayıt anı. Böylece geçen yıl yürünüp bugün içe aktarılan rota "bu ay" sayılmaz.
    /// </summary>
    public static DateTime WalkedAtUtc(IReadOnlyList<TrackPointDto> points, DateTime nowUtc)
    {
        var start = points.Where(p => p.Time.HasValue).Select(p => p.Time!.Value.UtcDateTime).DefaultIfEmpty(nowUtc).Min();
        return start <= nowUtc ? start : nowUtc;
    }

    /// <summary>
    /// Noktaların saatleri (UTC), ancak hepsinde saat varsa ve zaman geri gitmiyorsa. Yarım ya da
    /// karışık saatler fotoğrafı yanlış yere koyar; o durumda hiç saklamıyoruz.
    /// </summary>
    public static DateTime[]? PointTimesOf(IReadOnlyList<TrackPointDto> points)
    {
        var times = new DateTime[points.Count];
        for (var i = 0; i < points.Count; i++)
        {
            if (points[i].Time is not { } t) return null;
            times[i] = t.UtcDateTime;
            if (i > 0 && times[i] < times[i - 1]) return null;
        }
        return times;
    }

    /// <summary>
    /// Çok sık kaydedilmiş uzun izlerde (ör. saatlerce saniyede bir nokta) sınırı aşmamak için
    /// eşit aralıklarla nokta atlar; ilk ve son nokta korunur.
    /// </summary>
    public static IReadOnlyList<TrackPointDto> Thin(IReadOnlyList<TrackPointDto> points, int max)
    {
        if (points.Count <= max) return points;
        var step = (double)(points.Count - 1) / (max - 1);
        return Enumerable.Range(0, max).Select(i => points[(int)Math.Round(i * step)]).ToList();
    }

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max].TrimEnd();

    /// <summary>
    /// GPS bazen bir noktanın irtifasını vermez. O noktaya en yakın bilinen irtifayı
    /// (önce geriye, yoksa ileriye bakarak) koyarız. Hiçbir noktada irtifa yoksa null döner.
    /// </summary>
    public static double[]? FillMissingElevations(IReadOnlyList<TrackPointDto> points)
    {
        var firstKnown = points.FirstOrDefault(p => p.Elevation.HasValue)?.Elevation;
        if (firstKnown is null) return null;

        var result = new double[points.Count];
        var last = firstKnown.Value; // baştaki boşlukları ilk bilinen değerle doldur
        for (var i = 0; i < points.Count; i++)
        {
            last = points[i].Elevation ?? last;
            result[i] = last;
        }
        return result;
    }

    private async Task<Trail?> GetVisibleAsync(Guid id, CancellationToken ct)
    {
        var trail = await trails.GetByIdAsync(id, ct);

        // Gizli rotayı sadece sahibi görebilir. Başkasına "yok" diyoruz ki varlığı bile anlaşılmasın.
        if (trail is null || (!trail.IsPublic && trail.UserId != currentUser.UserId))
            return null;

        return trail;
    }

    private static TrailDetailsResponse ToResponse(Trail t) => new(
        t.Id,
        t.Title,
        t.Description,
        t.Difficulty,
        t.DistanceMeters,
        t.ElevationGainMeters,
        t.HasElevation,
        t.DurationSeconds,
        t.EstimatedMinutes,
        StartLatitude: t.StartPoint.Y,
        StartLongitude: t.StartPoint.X,
        PointCount: t.Path.NumPoints,
        t.IsPublic,
        OwnerUserName: t.User?.UserName,
        t.CreatedAt,
        IsPlanned: t.IsPlanned);
}
