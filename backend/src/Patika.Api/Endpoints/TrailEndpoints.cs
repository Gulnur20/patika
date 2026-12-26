using Patika.Application.Common;
using Patika.Application.Recommendations;
using Patika.Application.Trails;
using Patika.Application.Weather;
using Patika.Domain.Enums;

namespace Patika.Api.Endpoints;

public static class TrailEndpoints
{
    public static IEndpointRouteBuilder MapTrailEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/trails").WithTags("Trails");

        // Herkese açık rotalar, en yeniden eskiye: /api/trails?page=1&pageSize=20
        group.MapGet("/", async (int? page, int? pageSize, ITrailService trails, CancellationToken ct) =>
            Results.Ok(await trails.ListPublicAsync(new TrailListQuery(page ?? 1, pageSize ?? 20), ct)))
        .WithName("ListTrails")
        .Produces<PagedResult<TrailSummaryResponse>>();

        // Benim rotalarım (gizliler dahil): "Geçmiş yürüyüşlerim" ekranı bunu kullanacak.
        // ?planned=true: sadece haritada planladıklarım, false: sadece yürüdüklerim, yoksa hepsi.
        group.MapGet("/mine", async (int? page, int? pageSize, bool? planned, ITrailService trails, CancellationToken ct) =>
            Results.Ok(await trails.ListMineAsync(new TrailListQuery(page ?? 1, pageSize ?? 20, planned), ct)))
        .RequireAuthorization() // giriş yapmadan "benim rotalarım" olmaz → 401
        .WithName("ListMyTrails")
        .Produces<PagedResult<TrailSummaryResponse>>()
        .Produces(StatusCodes.Status401Unauthorized);

        // Benim istatistiklerim: /api/trails/mine/stats?tz=Europe/Istanbul
        // tz verilmezse UTC. "Bu ay" sınırı kullanıcının saatine göre çizilir.
        group.MapGet("/mine/stats", async (string? tz, ITrailService trails, CancellationToken ct) =>
        {
            if (!TrailStatsCalculator.TryResolveTimeZone(tz, out var timeZone))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["tz"] = [Lang.Pick("Saat dilimi tanınmadı. Örnek: Europe/Istanbul", "Unknown time zone. Example: Europe/Istanbul")]
                });

            return Results.Ok(await trails.GetMyStatsAsync(timeZone, ct));
        })
        .RequireAuthorization()
        .WithName("GetMyTrailStats")
        .Produces<TrailStatsResponse>()
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status401Unauthorized);

        // Yıllık özetim: /api/trails/mine/year?year=2026&tz=Europe/Istanbul (year verilmezse bu yıl).
        group.MapGet("/mine/year", async (int? year, string? tz, ITrailService trails, CancellationToken ct) =>
        {
            if (!TrailStatsCalculator.TryResolveTimeZone(tz, out var timeZone))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["tz"] = [Lang.Pick("Saat dilimi tanınmadı. Örnek: Europe/Istanbul", "Unknown time zone. Example: Europe/Istanbul")]
                });

            var review = await trails.GetMyYearAsync(year, timeZone, ct);
            return review is null
                ? Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["year"] = [Lang.Pick("Bu yılın özeti gösterilemez.", "No review for this year.")]
                })
                : Results.Ok(review);
        })
        .RequireAuthorization()
        .WithName("GetMyYearReview")
        .Produces<YearReviewResponse>()
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status401Unauthorized);

        // Kişisel hızım: tahmini süreyle çarpılacak katsayı (3 yürüyüşten azsa null).
        group.MapGet("/mine/pace", async (ITrailService trails, CancellationToken ct) =>
            Results.Ok(await trails.GetMyPaceAsync(ct)))
        .RequireAuthorization()
        .WithName("GetMyPace")
        .Produces<PersonalPaceResponse>()
        .Produces(StatusCodes.Status401Unauthorized);

        // Isı haritam: bütün yürüyüşlerimin sadeleştirilmiş çizgileri (gizliler dahil, sadece bana).
        group.MapGet("/mine/heatmap", async (ITrailService trails, CancellationToken ct) =>
            Results.Ok(await trails.GetMyHeatmapAsync(ct)))
        .RequireAuthorization()
        .WithName("GetMyHeatmap")
        .Produces<TrailHeatmapResponse>()
        .Produces(StatusCodes.Status401Unauthorized);

        // Favorilerim, son eklenen önce: /api/trails/favorites?page=1&pageSize=20
        group.MapGet("/favorites", async (int? page, int? pageSize, ITrailService trails, CancellationToken ct) =>
            Results.Ok(await trails.ListMyFavoritesAsync(new TrailListQuery(page ?? 1, pageSize ?? 20), ct)))
        .RequireAuthorization()
        .WithName("ListMyFavorites")
        .Produces<PagedResult<TrailSummaryResponse>>()
        .Produces(StatusCodes.Status401Unauthorized);

        // Favoriye ekle / çıkar. PUT ve DELETE "tekrarlanabilir": iki kez basmak hata değil, sonuç aynı.
        group.MapPut("/{id:guid}/favorite", async (Guid id, ITrailService trails, CancellationToken ct) =>
            await trails.SetFavoriteAsync(id, favorite: true, ct) ? Results.NoContent() : Results.NotFound())
        .RequireAuthorization()
        .WithName("AddFavorite")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status401Unauthorized);

        group.MapDelete("/{id:guid}/favorite", async (Guid id, ITrailService trails, CancellationToken ct) =>
        {
            await trails.SetFavoriteAsync(id, favorite: false, ct);
            return Results.NoContent();
        })
        .RequireAuthorization()
        .WithName("RemoveFavorite")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status401Unauthorized);

        // Kişisel rekor: bu yürüyüşüm, aynı rotadaki önceki yürüyüşlerimle karşılaştırıldığında.
        // Başkasının rotası, planlanmış ya da süresi bilinmeyen rota için 404.
        group.MapGet("/{id:guid}/record", async (Guid id, ITrailService trails, CancellationToken ct) =>
            await trails.GetMyRecordAsync(id, ct) is { } record ? Results.Ok(record) : Results.NotFound())
        .RequireAuthorization()
        .WithName("GetMyTrailRecord")
        .Produces<TrailRecordResponse>()
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status401Unauthorized);

        // Rotanın başlangıcındaki hava: şimdi + 3 günlük tahmin, gün doğumu/batımı (Open-Meteo).
        // Hava servisi o an cevap vermezse 503: telefon kartı havasız gösterir.
        group.MapGet("/{id:guid}/weather", async (Guid id, HttpContext http, ITrailWeatherService weather, CancellationToken ct) =>
        {
            var result = await weather.GetForTrailAsync(id, ct);
            if (!result.TrailFound) return Results.NotFound();
            if (result.Forecast is null)
                return Results.Problem(Lang.Pick("Hava durumu şu an alınamadı.", "The weather is not available right now."), statusCode: StatusCodes.Status503ServiceUnavailable);

            http.Response.Headers.CacheControl = "private, max-age=600"; // telefon 10 dk tekrar sormasın
            return Results.Ok(result.Forecast);
        })
        .WithName("GetTrailWeather")
        .Produces<WeatherForecast>()
        .Produces(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        // "Senin için": /api/trails/recommended?lat=37.21&lon=28.36
        // Konum verilmezse son yürüyüşün başladığı yere göre. Giriş yapılmamışsa yakındaki beğenilen rotalar.
        group.MapGet("/recommended", async (double? lat, double? lon, double? radiusKm, int? max,
            IRecommendationService recommendations, CancellationToken ct) =>
        {
            var (result, errors) = await recommendations.RecommendAsync(new RecommendationQuery(lat, lon, radiusKm, max), ct);
            return errors.Count > 0 ? Results.ValidationProblem(errors) : Results.Ok(result);
        })
        .WithName("RecommendTrails")
        .Produces<RecommendationsResponse>()
        .ProducesValidationProblem();

        // ⭐ Yakınımdaki rotalar:
        // /api/trails/nearby?lat=37.21&lon=28.36&radiusKm=10&minLengthKm=3&maxLengthKm=7&difficulty=Easy
        // difficulty birden çok verilebilir: &difficulty=Easy&difficulty=Moderate
        group.MapGet("/nearby", async (
            double? lat, double? lon, double? radiusKm, double? minLengthKm, double? maxLengthKm,
            Difficulty[]? difficulty, int? page, int? pageSize,
            ITrailService trails, CancellationToken ct) =>
        {
            var query = new TrailNearbyQuery(
                lat, lon,
                radiusKm ?? TrailNearbyQuery.DefaultRadiusKm,
                minLengthKm, maxLengthKm,
                difficulty, page ?? 1, pageSize ?? 20);

            var errors = TrailNearbyQueryValidator.Validate(query);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            return Results.Ok(await trails.SearchNearbyAsync(query, ct));
        })
        .WithName("SearchNearbyTrails")
        .Produces<PagedResult<TrailSummaryResponse>>()
        .ProducesValidationProblem();

        // İsimle arama: /api/trails/search?q=karia&lat=37.21&lon=28.36
        // Türkçe karakter fark etmez ("mugla" → "Muğla"), küçük yazım hataları tolere edilir ("karya" → "Karia").
        group.MapGet("/search", async (string? q, double? lat, double? lon, int? page, int? pageSize,
            ITrailService trails, CancellationToken ct) =>
        {
            var query = new TrailNameSearchQuery(q, lat, lon, page ?? 1, pageSize ?? 20);
            var errors = TrailNameSearchQueryValidator.Validate(query);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            return Results.Ok(await trails.SearchByNameAsync(query, ct));
        })
        .WithName("SearchTrailsByName")
        .Produces<PagedResult<TrailSummaryResponse>>()
        .ProducesValidationProblem();

        // Telefon yürüyüş bitince GPS noktalarını buraya gönderir.
        group.MapPost("/", async (CreateTrailRequest request, ITrailService trails, CancellationToken ct) =>
        {
            var errors = CreateTrailValidator.Validate(request);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            var created = await trails.CreateAsync(request, ct);
            return Results.CreatedAtRoute("GetTrailById", new { id = created.Id }, created);
        })
        .RequireAuthorization() // rota kaydetmek için giriş gerekli; okumak herkese açık
        .WithName("CreateTrail")
        .Produces<TrailDetailsResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status401Unauthorized);

        // Haritada çizilen rota: noktalar arası düz çizgi, yükseklik uydu verisinden. "Planlanan rota" olarak kaydedilir.
        group.MapPost("/plan", async (PlanTrailRequest request, ITrailPlanService planner, CancellationToken ct) =>
        {
            var result = await planner.PlanAsync(request, ct);
            return result.Trail is { } created
                ? Results.CreatedAtRoute("GetTrailById", new { id = created.Id }, created)
                : Results.ValidationProblem(result.Errors);
        })
        .RequireAuthorization()
        .WithName("PlanTrail")
        .Produces<TrailDetailsResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status401Unauthorized);

        // Başka uygulamanın GPX dosyasını içe aktar. Gövde: dosyanın kendisi (Content-Type: application/gpx+xml).
        // /api/trails/import/gpx?isPublic=false&fileName=sabah.gpx — varsayılan gizli: dosyada ev konumu olabilir.
        group.MapPost("/import/gpx", async (HttpRequest http, bool? isPublic, string? fileName,
            ITrailService trails, CancellationToken ct) =>
        {
            var gpx = await ReadLimitedAsync(http.Body, MaxGpxBytes, ct);
            if (gpx is null)
                return Results.Problem(Lang.Pick($"GPX dosyası en fazla {MaxGpxBytes / 1024 / 1024} MB olabilir.", $"A GPX file can be at most {MaxGpxBytes / 1024 / 1024} MB."),
                    statusCode: StatusCodes.Status413PayloadTooLarge);

            var result = await trails.ImportGpxAsync(gpx, isPublic ?? false, fileName, ct);
            return result.Trail is { } created
                ? Results.CreatedAtRoute("GetTrailById", new { id = created.Id }, created)
                : Results.ValidationProblem(result.Errors);
        })
        .RequireAuthorization()
        .Accepts<string>(GpxFile.ContentType)
        .WithName("ImportGpx")
        .Produces<TrailDetailsResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status413PayloadTooLarge)
        .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/{id:guid}", async (Guid id, ITrailService trails, CancellationToken ct) =>
            await trails.GetByIdAsync(id, ct) is { } trail
                ? Results.Ok(trail)
                : Results.NotFound())
        .WithName("GetTrailById")
        .Produces<TrailDetailsResponse>()
        .Produces(StatusCodes.Status404NotFound);

        // Rotanın adını, açıklamasını, zorluğunu ve gizliliğini değiştir. Çizgi (GPS noktaları) değişmez.
        // Başkasının rotası için 404: silmedeki gibi, "var ama senin değil" demiyoruz.
        group.MapPut("/{id:guid}", async (Guid id, UpdateTrailRequest request, ITrailService trails, CancellationToken ct) =>
        {
            var errors = CreateTrailValidator.ValidateUpdate(request);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            return await trails.UpdateMineAsync(id, request, ct) is { } updated
                ? Results.Ok(updated)
                : Results.NotFound();
        })
        .RequireAuthorization()
        .WithName("UpdateTrail")
        .Produces<TrailDetailsResponse>()
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status401Unauthorized);

        // Sadece sahibi silebilir. Başkasının rotası için de 404: "var ama senin değil" bile demiyoruz.
        group.MapDelete("/{id:guid}", async (Guid id, ITrailService trails, CancellationToken ct) =>
            await trails.DeleteMineAsync(id, ct) ? Results.NoContent() : Results.NotFound())
        .RequireAuthorization()
        .WithName("DeleteTrail")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status401Unauthorized);

        // Haritada çizilecek yol, GeoJSON formatında.
        group.MapGet("/{id:guid}/path", async (Guid id, ITrailService trails, CancellationToken ct) =>
            await trails.GetPathAsync(id, ct) is { } feature
                ? Results.Json(feature, contentType: "application/geo+json")
                : Results.NotFound())
        .WithName("GetTrailPath")
        .Produces<TrailFeature>(contentType: "application/geo+json")
        .Produces(StatusCodes.Status404NotFound);

        // GPX dosyası: başka yürüyüş uygulamalarında / GPS cihazlarında açmak için. Erişim /path ile aynı.
        group.MapGet("/{id:guid}/gpx", async (Guid id, ITrailService trails, CancellationToken ct) =>
            await trails.GetGpxAsync(id, ct) is { } gpx
                ? Results.File(gpx.Content, GpxFile.ContentType, gpx.FileName)
                : Results.NotFound())
        .WithName("GetTrailGpx")
        .Produces(StatusCodes.Status200OK, contentType: GpxFile.ContentType)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    /// <summary>50.000 noktalı, saatli ve irtifalı bir iz ~8 MB tutar; bol pay bıraktık.</summary>
    private const int MaxGpxBytes = 20 * 1024 * 1024;

    /// <summary>
    /// Gövdeyi belleğe okur ama en fazla "limit" bayta kadar: kocaman bir dosya sunucunun
    /// belleğini dolduramasın. Sınır aşılırsa null.
    /// </summary>
    private static async Task<MemoryStream?> ReadLimitedAsync(Stream body, int limit, CancellationToken ct)
    {
        var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await body.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > limit)
            {
                await buffer.DisposeAsync();
                return null;
            }
            buffer.Write(chunk, 0, read);
        }
        buffer.Position = 0;
        return buffer;
    }
}
