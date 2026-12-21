using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using Patika.Application.Abstractions;
using Patika.Domain.Entities;
using Patika.Infrastructure.Persistence;

namespace Patika.Infrastructure.Repositories;

public sealed class TrailPhotoRepository(PatikaDbContext db) : ITrailPhotoRepository
{
    public async Task<PhotoUploadTarget?> GetUploadTargetAsync(Guid trailId, Guid userId, Point? location,
        double maxDistanceMeters, CancellationToken ct = default)
    {
        var visible = db.Trails.Where(t => t.Id == trailId && (t.IsPublic || t.UserId == userId));
        var userName = db.Users.Where(u => u.Id == userId).Select(u => u.UserName);

        // Konum varsa "rotanın çizgisine 1 km'den yakın mı?" sorusu da aynı sorguda: ST_DWithin(path, @konum, 1000).
        // Sayılar ve kullanıcı adı alt sorgu; rotanın binlerce noktası uygulamaya hiç gelmez.
        return location is null
            ? await visible
                .Select(t => new PhotoUploadTarget(
                    t.UserId,
                    userName.First(),
                    db.TrailPhotos.Count(p => p.TrailId == t.Id),
                    db.TrailPhotos.Count(p => p.TrailId == t.Id && p.UserId == userId),
                    false))
                .FirstOrDefaultAsync(ct)
            : await visible
                .Select(t => new PhotoUploadTarget(
                    t.UserId,
                    userName.First(),
                    db.TrailPhotos.Count(p => p.TrailId == t.Id),
                    db.TrailPhotos.Count(p => p.TrailId == t.Id && p.UserId == userId),
                    t.Path.IsWithinDistance(location, maxDistanceMeters)))
                .FirstOrDefaultAsync(ct);
    }

    /// <summary>Çok günlük bir yürüyüş de bulunsun diye fotoğraftan bu kadar önce başlamış olanlara da bakılır.</summary>
    private static readonly TimeSpan LongestWalk = TimeSpan.FromDays(3);

    public async Task<IReadOnlyList<TrailTimeline>> GetWalksAroundAsync(Guid userId, DateTime momentUtc,
        CancellationToken ct = default)
    {
        // Rotanın CreatedAt'i yürüyüşün başladığı an: fotoğraftan sonra (biraz tolerans) başlayan yürüyüş elenir.
        var from = momentUtc - LongestWalk;
        var to = momentUtc + TimeSpan.FromHours(1);
        var rows = await db.Trails
            .Where(t => t.UserId == userId && t.PointTimes != null && t.CreatedAt >= from && t.CreatedAt <= to)
            .OrderByDescending(t => t.CreatedAt)
            .Take(5)
            .Select(t => new { t.Id, t.Path, t.PointTimes })
            .ToListAsync(ct);
        return rows.Select(r => new TrailTimeline(r.Id, r.Path, r.PointTimes!)).ToList();
    }

    public Task<bool> IsNearTrailAsync(Guid trailId, Point point, double maxDistanceMeters, CancellationToken ct = default) =>
        db.Trails.AnyAsync(t => t.Id == trailId && t.Path.IsWithinDistance(point, maxDistanceMeters), ct);

    public async Task AddAsync(TrailPhoto photo, CancellationToken ct = default)
    {
        db.TrailPhotos.Add(photo); // photo.Image de eklenir (iki tablo, tek işlem)
        await db.SaveChangesAsync(ct);
    }

    public Task<TrailAccess?> GetTrailAccessAsync(Guid trailId, CancellationToken ct = default) =>
        db.Trails
          .Where(t => t.Id == trailId)
          .Select(t => new TrailAccess(t.UserId, t.IsPublic))
          .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<TrailPhoto>> ListByTrailAsync(Guid trailId, CancellationToken ct = default) =>
        await db.TrailPhotos
            .AsNoTracking()
            .Include(p => p.User)
            .Where(p => p.TrailId == trailId)
            .OrderBy(p => p.TakenAt ?? p.CreatedAt) // yürüyüşteki sırasıyla; tarihi bilinmeyen yüklendiği ana göre
            .ThenBy(p => p.Id)
            .ToListAsync(ct);

    public async Task<PhotoImageData?> GetImageAsync(Guid photoId, bool thumbnail, CancellationToken ct = default)
    {
        // Sadece istenen boyut okunur: önizleme isteğinde büyük resim veritabanından gelmez.
        var row = await db.TrailPhotoImages
            .Where(i => i.PhotoId == photoId)
            .Join(db.TrailPhotos, i => i.PhotoId, p => p.Id, (i, p) => new
            {
                Bytes = thumbnail ? i.Thumbnail : i.Full,
                p.Trail!.UserId,
                p.Trail.IsPublic
            })
            .FirstOrDefaultAsync(ct);

        return row is null ? null : new PhotoImageData(row.Bytes, new TrailAccess(row.UserId, row.IsPublic));
    }

    public async Task<bool> DeleteAsync(Guid photoId, Guid userId, CancellationToken ct = default) =>
        // Yetki sorgunun içinde: "DELETE ... WHERE id = @id AND (ekleyen = @userId OR rotanın sahibi = @userId)".
        // Rotanın sahibi kendi rotasına başkasının eklediği fotoğrafı da kaldırabilir. Resim cascade ile gider.
        await db.TrailPhotos
            .Where(p => p.Id == photoId && (p.UserId == userId || p.Trail!.UserId == userId))
            .ExecuteDeleteAsync(ct) > 0;
}
