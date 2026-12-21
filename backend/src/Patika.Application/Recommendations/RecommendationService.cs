using Patika.Application.Abstractions;
using Patika.Application.Common;

namespace Patika.Application.Recommendations;

public sealed record RecommendationQuery(double? Latitude, double? Longitude, double? RadiusKm, int? Max);

public interface IRecommendationService
{
    /// <summary>Doğrulama hatası varsa Errors dolu döner.</summary>
    Task<(RecommendationsResponse? Result, Dictionary<string, string[]> Errors)> RecommendAsync(
        RecommendationQuery query, CancellationToken ct = default);
}

/// <summary>
/// "Senin için" önerileri: konum verilmezse son yürüyüşünün başladığı yere göre. Giriş yapılmamışsa ya da hiç
/// yürüyüş yoksa yakındaki beğenilen rotalar.
/// </summary>
public sealed class RecommendationService(IRecommendationRepository repository, ICurrentUser currentUser) : IRecommendationService
{
    public const double DefaultRadiusKm = 50;
    public const double MaxRadiusKm = 200;
    public const int DefaultMax = 10;
    public const int MaxResults = 30;

    /// <summary>Puanlanan en fazla aday: yakından uzağa ilk 300 rota yeter, hesap da hızlı kalır.</summary>
    public const int MaxCandidates = 300;

    public async Task<(RecommendationsResponse? Result, Dictionary<string, string[]> Errors)> RecommendAsync(
        RecommendationQuery query, CancellationToken ct = default)
    {
        var errors = Validate(query);
        if (errors.Count > 0) return (null, errors);

        var userId = currentUser.UserId;
        var here = query.Latitude is { } lat && query.Longitude is { } lon
            ? Geography.Point(lat, lon)
            : userId is { } id ? await repository.GetLastWalkStartAsync(id, ct) : null;
        if (here is null) return (new RecommendationsResponse([], false, null), errors); // nereye göre bilinmiyor

        var habit = userId is { } me
            ? TrailRecommender.Habit(await repository.ListRecentWalksAsync(me, TrailRecommender.HabitWalkCount, ct))
            : null;
        var radiusMeters = (query.RadiusKm ?? DefaultRadiusKm) * 1000;
        var candidates = await repository.ListCandidatesAsync(here, radiusMeters, userId, MaxCandidates, ct);
        return (TrailRecommender.Recommend(candidates, habit, radiusMeters, query.Max ?? DefaultMax), errors);
    }

    public static Dictionary<string, string[]> Validate(RecommendationQuery q)
    {
        var errors = new Dictionary<string, string[]>();
        if (q.Latitude.HasValue != q.Longitude.HasValue)
            errors["lat"] = [Lang.Pick("Enlem ve boylam birlikte verilmeli.", "Latitude and longitude must be given together.")];
        if (q.Latitude is < -90 or > 90)
            errors["lat"] = [Lang.Pick("Enlem -90 ile 90 arasında olmalı.", "Latitude must be between -90 and 90.")];
        if (q.Longitude is < -180 or > 180)
            errors["lon"] = [Lang.Pick("Boylam -180 ile 180 arasında olmalı.", "Longitude must be between -180 and 180.")];
        if (q.RadiusKm is <= 0 or > MaxRadiusKm)
            errors["radiusKm"] = [Lang.Pick($"Yarıçap 0 ile {MaxRadiusKm} km arasında olmalı.", $"Radius must be between 0 and {MaxRadiusKm} km.")];
        if (q.Max is < 1 or > MaxResults)
            errors["max"] = [Lang.Pick($"En fazla {MaxResults} öneri istenebilir.", $"At most {MaxResults} recommendations can be requested.")];
        return errors;
    }
}
