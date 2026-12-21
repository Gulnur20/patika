using NetTopologySuite.Geometries;
using Patika.Application.Recommendations;

namespace Patika.Application.Abstractions;

public interface IRecommendationRepository
{
    /// <summary>Kullanıcının son yürüyüşlerinin ölçüleri (planlananlar hariç), en yeniden eskiye.</summary>
    Task<IReadOnlyList<WalkSample>> ListRecentWalksAsync(Guid userId, int max, CancellationToken ct = default);

    /// <summary>Son yürüyüşünün başlangıç noktası: konum verilmezse öneriler oraya göre. Yürüyüş yoksa null.</summary>
    Task<Point?> GetLastWalkStartAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Yakındaki herkese açık rotalar (yakından uzağa, en fazla max tane), yorum ortalamasıyla.
    /// excludeUserId verilirse o kişinin kendi rotaları ve yorum yaptığı (yani yürüdüğü) rotalar çıkarılır.
    /// </summary>
    Task<IReadOnlyList<RecommendationCandidate>> ListCandidatesAsync(Point here, double radiusMeters, Guid? excludeUserId,
        int max, CancellationToken ct = default);
}
