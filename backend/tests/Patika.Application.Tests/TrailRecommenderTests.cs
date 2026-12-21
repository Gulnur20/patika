using Patika.Application.Recommendations;
using Patika.Application.Trails;
using Patika.Domain.Enums;

namespace Patika.Application.Tests;

public class TrailRecommenderTests
{
    private static RecommendationCandidate Candidate(string title, double km, double fromYouKm = 5, double? rating = null,
        int reviews = 0, double gain = 0, bool hasElevation = false) =>
        new(new TrailSummaryResponse(Guid.NewGuid(), title, Difficulty.Easy, km * 1000, gain, hasElevation, 60, null,
                37, 28, true, "biri", DateTime.UtcNow, fromYouKm * 1000),
            fromYouKm * 1000, rating, reviews);

    [Fact]
    public void Habit_IsMedianOfRealWalks_IgnoringTinyOnes()
    {
        var habit = TrailRecommender.Habit(
        [
            new WalkSample(4000, 100, true),
            new WalkSample(6000, 300, true),
            new WalkSample(5000, 0, false), // yokuş bilinmiyor: uzunluğa sayılır, yokuşa sayılmaz
            new WalkSample(300, 5, true),   // yanlışlıkla başlatılmış kayıt
        ])!;

        Assert.Equal(5000, habit.TypicalDistanceMeters);
        Assert.Equal(200, habit.TypicalElevationGainMeters);
        Assert.Equal(5750, habit.TargetDistanceMeters, 3); // %15 fazlası
    }

    [Fact]
    public void Habit_NullWithoutWalks() =>
        Assert.Null(TrailRecommender.Habit([new WalkSample(200, 0, false)]));

    [Fact]
    public void Closeness_IsRatioBased()
    {
        Assert.Equal(1, TrailRecommender.Closeness(5000, 5000));
        Assert.Equal(0, TrailRecommender.Closeness(2500, 5000));
        Assert.Equal(0, TrailRecommender.Closeness(10000, 5000));
        Assert.Equal(TrailRecommender.Closeness(6000, 5000), TrailRecommender.Closeness(12000, 10000), 6);
    }

    [Fact]
    public void Recommend_PrefersLengthNearTarget_OverCloserButWrongLength()
    {
        var habit = new WalkHabit(5000, null); // hedef 5,75 km
        var result = TrailRecommender.Recommend(
        [
            Candidate("Çok kısa ama dibinde", 1.5, fromYouKm: 0.5),
            Candidate("Tam uygun", 6, fromYouKm: 10),
            Candidate("Çok uzun", 25, fromYouKm: 1),
        ], habit, radiusMeters: 50_000, max: 10);

        Assert.True(result.Personalized);
        Assert.Equal(["Tam uygun"], result.Items.Select(i => i.Trail.Title)); // yarısından kısa / iki katından uzun önerilmez
        Assert.Equal(5750, result.TargetDistanceMeters!.Value, 3);
    }

    [Fact]
    public void Recommend_WithoutHabit_UsesProximityAndRatings()
    {
        var result = TrailRecommender.Recommend(
        [
            Candidate("Uzak, yorumsuz", 3, fromYouKm: 40),
            Candidate("Yakın, beğenilen", 12, fromYouKm: 2, rating: 4.8, reviews: 6),
            Candidate("Yakın, beğenilmeyen", 5, fromYouKm: 2, rating: 1.5, reviews: 6),
        ], habit: null, radiusMeters: 50_000, max: 10);

        Assert.False(result.Personalized);
        Assert.Null(result.TargetDistanceMeters);
        Assert.Equal("Yakın, beğenilen", result.Items[0].Trail.Title);
        Assert.Equal("Uzak, yorumsuz", result.Items[^1].Trail.Title);
    }

    [Fact]
    public void FewReviews_CountLessThanMany()
    {
        var one = TrailRecommender.RatingScore(Candidate("Tek 5", 5, rating: 5, reviews: 1));
        var many = TrailRecommender.RatingScore(Candidate("On 4,8", 5, rating: 4.8, reviews: 10));
        Assert.True(many > one);
        Assert.Equal(0.5, TrailRecommender.RatingScore(Candidate("Yorumsuz", 5)));
    }

    [Fact]
    public void Reasons_DescribeWhy()
    {
        var habit = new WalkHabit(5000, null);
        Assert.Equal(
            [RecommendationReason.SimilarLength, RecommendationReason.Nearby, RecommendationReason.HighlyRated],
            TrailRecommender.Reasons(Candidate("a", 5.2, fromYouKm: 1, rating: 4.7, reviews: 3), habit));
        Assert.Equal([RecommendationReason.StepUp], TrailRecommender.Reasons(Candidate("b", 7, fromYouKm: 10), habit));
        Assert.Empty(TrailRecommender.Reasons(Candidate("c", 7, fromYouKm: 10, rating: 5, reviews: 1), habit: null));
    }

    [Fact]
    public void Validate_RejectsHalfALocationAndBadRanges()
    {
        Assert.Empty(RecommendationService.Validate(new RecommendationQuery(null, null, null, null)));
        Assert.Contains("lat", RecommendationService.Validate(new RecommendationQuery(37, null, null, null)).Keys);
        Assert.Contains("lon", RecommendationService.Validate(new RecommendationQuery(37, 190, null, null)).Keys);
        Assert.Contains("radiusKm", RecommendationService.Validate(new RecommendationQuery(37, 28, 500, null)).Keys);
        Assert.Contains("max", RecommendationService.Validate(new RecommendationQuery(37, 28, null, 0)).Keys);
    }
}
