using Microsoft.EntityFrameworkCore;
using Patika.Application.Abstractions;
using Patika.Domain.Entities;
using Patika.Infrastructure.Persistence;

namespace Patika.Infrastructure.Repositories;

public sealed class TrailRepository(PatikaDbContext db) : ITrailRepository
{
    public async Task AddAsync(Trail trail, CancellationToken ct = default)
    {
        db.Trails.Add(trail);
        await db.SaveChangesAsync(ct);
    }

    public Task<Trail?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Trails
          .AsNoTracking()
          .Include(t => t.User)
          .FirstOrDefaultAsync(t => t.Id == id, ct);
}
