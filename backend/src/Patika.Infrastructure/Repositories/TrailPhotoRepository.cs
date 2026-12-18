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
        var mine = db.Trails.Where(t => t.Id == trailId && t.UserId == userId);

        // Konum varsa "rotanın çizgisine 1 km'den yakın mı?" sorusu da aynı sorguda: ST_DWithin(path, @konum, 1000).
        // Fotoğraf sayısı alt sorgu; rotanın binlerce noktası uygulamaya hiç gelmez.
        return location is null
            ? await mine
                .Select(t => new PhotoUploadTarget(db.TrailPhotos.Count(p => p.TrailId == t.Id), false))
                .FirstOrDefaultAsync(ct)
            : await mine
                .Select(t => new PhotoUploadTarget(
                    db.TrailPhotos.Count(p => p.TrailId == t.Id),
                    t.Path.IsWithinDistance(location, maxDistanceMeters)))
                .FirstOrDefaultAsync(ct);
    }

    public async Task<TrailTimeline?> GetTimelineAsync(Guid trailId, CancellationToken ct = default)
    {
        var row = await db.Trails
            .Where(t => t.Id == trailId && t.PointTimes != null)
            .Select(t => new { t.Path, t.PointTimes })
            .FirstOrDefaultAsync(ct);
        return row is null ? null : new TrailTimeline(row.Path, row.PointTimes!);
    }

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

    public async Task<bool> DeleteOwnedAsync(Guid photoId, Guid userId, CancellationToken ct = default) =>
        // Sahiplik sorgunun içinde: "DELETE ... WHERE id = @id AND rotanın sahibi = @userId". Resim cascade ile gider.
        await db.TrailPhotos.Where(p => p.Id == photoId && p.Trail!.UserId == userId).ExecuteDeleteAsync(ct) > 0;
}
