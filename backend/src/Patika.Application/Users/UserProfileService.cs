using Patika.Application.Trails;

namespace Patika.Application.Users;

/// <summary>
/// Bir kullanıcının herkese açık profili: sadece zaten herkesin görebildiği şeyler (açık rotaları,
/// açık rotalara yazdığı yorumlar ve eklediği fotoğraflar). E-posta ve gizli rotalar hiç yer almaz.
/// </summary>
/// <param name="WalkCount">Herkese açık yürüyüşleri (planlananlar hariç).</param>
/// <param name="TotalDistanceMeters">Bu yürüyüşlerin toplamı.</param>
public sealed record UserProfileResponse(
    string UserName,
    DateTime JoinedAt,
    int WalkCount,
    double TotalDistanceMeters,
    int ReviewCount,
    int PhotoCount,
    IReadOnlyList<ProfileReview> RecentReviews,
    IReadOnlyList<ProfilePhoto> RecentPhotos);

public sealed record ProfileReview(Guid TrailId, string TrailTitle, int Rating, string? Text, DateTime UpdatedAt);

public sealed record ProfilePhoto(Guid Id, Guid TrailId, string ImageUrl, string ThumbnailUrl);

public interface IUserProfileRepository
{
    /// <summary>Kullanıcı adı büyük/küçük harf duyarsız. Kullanıcı yoksa null.</summary>
    Task<UserProfileResponse?> GetAsync(string userName, int recentReviews, int recentPhotos, CancellationToken ct = default);

    /// <summary>Kullanıcının herkese açık rotaları, yeniden eskiye. Kullanıcı yoksa null.</summary>
    Task<PagedResult<TrailSummaryResponse>?> ListPublicTrailsAsync(string userName, TrailListQuery query, CancellationToken ct = default);
}

public interface IUserProfileService
{
    Task<UserProfileResponse?> GetAsync(string userName, CancellationToken ct = default);
    Task<PagedResult<TrailSummaryResponse>?> ListTrailsAsync(string userName, TrailListQuery query, CancellationToken ct = default);
}

public sealed class UserProfileService(IUserProfileRepository profiles) : IUserProfileService
{
    public const int RecentReviews = 5;
    public const int RecentPhotos = 12;

    public Task<UserProfileResponse?> GetAsync(string userName, CancellationToken ct = default) =>
        string.IsNullOrWhiteSpace(userName) ? Task.FromResult<UserProfileResponse?>(null)
            : profiles.GetAsync(userName, RecentReviews, RecentPhotos, ct);

    public Task<PagedResult<TrailSummaryResponse>?> ListTrailsAsync(string userName, TrailListQuery query, CancellationToken ct = default) =>
        string.IsNullOrWhiteSpace(userName) ? Task.FromResult<PagedResult<TrailSummaryResponse>?>(null)
            : profiles.ListPublicTrailsAsync(userName, query.Normalize(), ct);
}
