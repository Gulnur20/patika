using Patika.Application.Trails;

namespace Patika.Application.Recommendations;

/// <summary>Neden önerildi: telefonda "Alıştığın uzunlukta", "Biraz daha uzun" gibi yazılır.</summary>
public enum RecommendationReason
{
    /// <summary>Son yürüyüşlerine yakın uzunlukta.</summary>
    SimilarLength = 1,

    /// <summary>Alıştığından biraz uzun: kendini zorlamak için.</summary>
    StepUp = 2,

    /// <summary>Başlangıcı yakında (3 km'den az).</summary>
    Nearby = 3,

    /// <summary>Ortalama puanı yüksek (en az 2 yorum, 4,5 ve üstü).</summary>
    HighlyRated = 4,
}

/// <summary>Kullanıcının bir yürüyüşünün ölçüleri (sadece kendi, planlanmamış yürüyüşleri).</summary>
public sealed record WalkSample(double DistanceMeters, double ElevationGainMeters, bool HasElevation);

/// <summary>Öneri adayı: yakındaki herkese açık bir rota, yorum ortalamasıyla.</summary>
public sealed record RecommendationCandidate(TrailSummaryResponse Trail, double DistanceFromYouMeters, double? AverageRating, int ReviewCount);

public sealed record RecommendedTrail(
    TrailSummaryResponse Trail,
    IReadOnlyList<RecommendationReason> Reasons,
    double? AverageRating,
    int ReviewCount);

public sealed record RecommendationsResponse(
    IReadOnlyList<RecommendedTrail> Items,
    /// <summary>Yürüyüş geçmişine göre mi (true), yoksa yakındaki beğenilen rotalar mı (false).</summary>
    bool Personalized,
    /// <summary>Hedeflenen uzunluk: son yürüyüşlerin ortancasından biraz fazlası. Geçmiş yoksa null.</summary>
    double? TargetDistanceMeters);

/// <summary>Son yürüyüşlerden çıkarılan "alışkanlık": ortanca uzunluk ve yokuş.</summary>
public sealed record WalkHabit(double TypicalDistanceMeters, double? TypicalElevationGainMeters)
{
    /// <summary>Hedef, alışılandan %15 uzun: hep aynı rotalar değil, yavaş yavaş biraz daha fazlası.</summary>
    public double TargetDistanceMeters => Math.Max(TrailRecommender.MinTargetMeters, TypicalDistanceMeters * TrailRecommender.StepUpFactor);

    public double? TargetElevationGainMeters => TypicalElevationGainMeters * TrailRecommender.StepUpFactor;
}

/// <summary>
/// Rota önerisi, saf hesap (veritabanı yok, test edilebilir). Her aday 0–1 arası puanlarla tartılır:
/// uzunluk hedefe ne kadar yakın, yokuş alışılana ne kadar yakın, başlangıç ne kadar yakın, yorumlar ne kadar iyi.
/// Yürüyüş geçmişi yoksa sadece yakınlık ve yorumlara bakılır.
/// </summary>
public static class TrailRecommender
{
    public const double StepUpFactor = 1.15;
    public const double MinTargetMeters = 2_000;
    public const double NearbyMeters = 3_000;

    /// <summary>Alışkanlık için bakılan son yürüyüş sayısı.</summary>
    public const int HabitWalkCount = 20;

    /// <summary>Kısa (1 km'den az) kayıtlar alışkanlığı bozmasın: denemeler, yanlışlıkla başlatılanlar.</summary>
    public const double MinWalkMeters = 1_000;

    public static WalkHabit? Habit(IEnumerable<WalkSample> walks)
    {
        var real = walks.Where(w => w.DistanceMeters >= MinWalkMeters).ToList();
        if (real.Count == 0) return null;
        var withElevation = real.Where(w => w.HasElevation).Select(w => w.ElevationGainMeters).ToList();
        return new WalkHabit(
            Median(real.Select(w => w.DistanceMeters).ToList()),
            withElevation.Count > 0 ? Median(withElevation) : null);
    }

    public static RecommendationsResponse Recommend(
        IReadOnlyList<RecommendationCandidate> candidates, WalkHabit? habit, double radiusMeters, int max)
    {
        var ranked = candidates
            .Select(c => (Candidate: c, Score: Score(c, habit, radiusMeters)))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Candidate.DistanceFromYouMeters)
            .Take(max)
            .Select(x => new RecommendedTrail(x.Candidate.Trail, Reasons(x.Candidate, habit), x.Candidate.AverageRating, x.Candidate.ReviewCount))
            .ToList();
        return new RecommendationsResponse(ranked, habit is not null, habit?.TargetDistanceMeters);
    }

    /// <summary>0 (önerme) – 1 (çok uygun).</summary>
    public static double Score(RecommendationCandidate c, WalkHabit? habit, double radiusMeters)
    {
        var proximity = Math.Clamp(1 - c.DistanceFromYouMeters / radiusMeters, 0, 1);
        var rating = RatingScore(c);

        if (habit is null)
            return 0.6 * proximity + 0.4 * rating;

        var length = Closeness(c.Trail.DistanceMeters, habit.TargetDistanceMeters);
        if (length == 0) return 0; // yarısından kısa ya da iki katından uzun: hiç önerme

        // Yokuş biliniyorsa onu da tart; bilinmiyorsa (ör. OpenStreetMap rotası) uzunluğun ağırlığı artar.
        var elevation = habit.TargetElevationGainMeters is { } targetGain && c.Trail.HasElevation
            ? Closeness(c.Trail.ElevationGainMeters + 50, targetGain + 50) // +50: düz rotalarda küçük farklar abartılmasın
            : (double?)null;

        return elevation is { } e
            ? 0.45 * length + 0.15 * e + 0.25 * proximity + 0.15 * rating
            : 0.6 * length + 0.25 * proximity + 0.15 * rating;
    }

    public static IReadOnlyList<RecommendationReason> Reasons(RecommendationCandidate c, WalkHabit? habit)
    {
        var reasons = new List<RecommendationReason>();
        if (habit is not null)
        {
            var ratio = c.Trail.DistanceMeters / habit.TypicalDistanceMeters;
            if (ratio is >= 0.8 and <= 1.1) reasons.Add(RecommendationReason.SimilarLength);
            else if (ratio is > 1.1 and <= 1.6) reasons.Add(RecommendationReason.StepUp);
        }
        if (c.DistanceFromYouMeters < NearbyMeters) reasons.Add(RecommendationReason.Nearby);
        if (c.ReviewCount >= 2 && c.AverageRating >= 4.5) reasons.Add(RecommendationReason.HighlyRated);
        return reasons;
    }

    /// <summary>
    /// Değer hedefe ne kadar yakın: aynıysa 1, yarısı ya da iki katıysa 0 (oran olarak, yani 5 km'ye 6 km ile
    /// 10 km'ye 12 km aynı yakınlıkta).
    /// </summary>
    public static double Closeness(double value, double target)
    {
        if (value <= 0 || target <= 0) return 0;
        return Math.Max(0, 1 - Math.Abs(Math.Log(value / target)) / Math.Log(2));
    }

    /// <summary>
    /// Yorumlar: yorum yoksa nötr (0,5). 5 yıldız 1'e, 1 yıldız 0'a çeker; az yorumda etkisi zayıf
    /// (tek bir 5 yıldız, 10 tane 4,8'i geçmesin).
    /// </summary>
    public static double RatingScore(RecommendationCandidate c)
    {
        if (c.ReviewCount == 0 || c.AverageRating is not { } average) return 0.5;
        var confidence = Math.Min(1, c.ReviewCount / 5.0);
        return 0.5 + confidence * ((average - 1) / 4 - 0.5);
    }

    private static double Median(List<double> values)
    {
        values.Sort();
        var mid = values.Count / 2;
        return values.Count % 2 == 1 ? values[mid] : (values[mid - 1] + values[mid]) / 2;
    }
}
