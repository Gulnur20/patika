using Microsoft.EntityFrameworkCore;
using Patika.Application.Abstractions;
using Patika.Domain.Entities;
using Patika.Infrastructure.Persistence;

namespace Patika.Infrastructure.Repositories;

public sealed class UserRepository(PatikaDbContext db) : IUserRepository
{
    public Task<bool> UserNameExistsAsync(string normalizedUserName, CancellationToken ct = default) =>
        db.Users.AnyAsync(u => u.NormalizedUserName == normalizedUserName, ct);

    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct = default) =>
        db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, ct);

    public Task<User?> FindByLoginAsync(string normalizedLogin, CancellationToken ct = default) =>
        db.Users.AsNoTracking().FirstOrDefaultAsync(
            u => u.NormalizedUserName == normalizedLogin || u.NormalizedEmail == normalizedLogin, ct);

    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct);

    public async Task AddAsync(User user, CancellationToken ct = default)
    {
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
    }
}
