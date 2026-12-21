using Microsoft.EntityFrameworkCore;
using Patika.Application.Trails;
using Patika.Application.Users;
using Patika.Domain.Entities;
using Patika.Infrastructure.Persistence;

namespace Patika.Infrastructure.Repositories;

public sealed class UserProfileRepository(PatikaDbContext db, TrailRepository trails) : IUserProfileRepository
{
    public async Task<UserProfileResponse?> GetAsync(string userName, int recentReviews, int recentPhotos,
        CancellationToken ct = default)
    {
        if (await FindAsync(userName, ct) is not { } user) return null;

        // Her şeyde aynı kural: sadece herkese açık rotalar. Rota sonradan gizlenirse yorumu ve
        // fotoğrafı da profilden düşer (rotanın kendi sayfasındaki gibi).
        var walks = db.Trails.Where(t => t.UserId == user.Id && t.IsPublic && !t.IsPlanned);
        var reviews = db.TrailReviews.Where(r => r.UserId == user.Id && r.Trail!.IsPublic);
        var photos = db.TrailPhotos.Where(p => p.UserId == user.Id && p.Trail!.IsPublic);

        // Aynı DbContext'te sorgular sırayla çalışmalı (paralel değil).
        var walkCount = await walks.CountAsync(ct);
        var distance = await walks.SumAsync(t => t.DistanceMeters, ct);
        var reviewCount = await reviews.CountAsync(ct);
        var photoCount = await photos.CountAsync(ct);
        var latestReviews = await reviews
            .OrderByDescending(r => r.UpdatedAt)
            .Take(recentReviews)
            .Select(r => new ProfileReview(r.TrailId, r.Trail!.Title, r.Rating, r.Text, r.UpdatedAt))
            .ToListAsync(ct);
        var latestPhotos = await photos
            .OrderByDescending(p => p.CreatedAt)
            .Take(recentPhotos)
            .Select(p => new { p.Id, p.TrailId })
            .ToListAsync(ct);

        return new UserProfileResponse(
            user.UserName, user.CreatedAt, walkCount, distance, reviewCount, photoCount,
            latestReviews,
            latestPhotos.Select(p => new ProfilePhoto(p.Id, p.TrailId, $"/api/photos/{p.Id}", $"/api/photos/{p.Id}/thumb")).ToList());
    }

    public async Task<PagedResult<TrailSummaryResponse>?> ListPublicTrailsAsync(string userName, TrailListQuery query,
        CancellationToken ct = default) =>
        await FindAsync(userName, ct) is { } user ? await trails.ListPublicByOwnerAsync(user.Id, query, ct) : null;

    private async Task<(Guid Id, string UserName, DateTime CreatedAt)?> FindAsync(string userName, CancellationToken ct)
    {
        var key = User.Normalize(userName);
        var row = await db.Users
            .Where(u => u.NormalizedUserName == key)
            .Select(u => new { u.Id, u.UserName, u.CreatedAt })
            .FirstOrDefaultAsync(ct);
        return row is null ? null : (row.Id, row.UserName, row.CreatedAt);
    }
}
