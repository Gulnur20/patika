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

    public Task<int?> GetTokenVersionAsync(Guid id, CancellationToken ct = default) =>
        db.Users.Where(u => u.Id == id).Select(u => (int?)u.TokenVersion).FirstOrDefaultAsync(ct);

    public async Task ConfirmEmailAsync(Guid id, DateTime confirmedAt, CancellationToken ct = default) =>
        await db.Users.Where(u => u.Id == id && u.EmailConfirmedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.EmailConfirmedAt, confirmedAt), ct);

    public async Task<User?> ResetPasswordAsync(Guid id, string passwordHash, DateTime confirmedAt, CancellationToken ct = default)
    {
        // Tek UPDATE: token_version = token_version + 1 veritabanında artar, aynı anda iki istek gelse de kaybolmaz.
        var changed = await db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.PasswordHash, passwordHash)
            .SetProperty(u => u.TokenVersion, u => u.TokenVersion + 1)
            .SetProperty(u => u.EmailConfirmedAt, u => u.EmailConfirmedAt ?? confirmedAt), ct);
        return changed == 0 ? null : await GetByIdAsync(id, ct);
    }

    public async Task AddAsync(User user, CancellationToken ct = default)
    {
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
    }

    // Tek SQL: DELETE FROM users WHERE id = ... Rotaları veritabanı siler (trails.user_id ON DELETE CASCADE),
    // binlerce rota da olsa hiçbiri belleğe yüklenmez.
    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default) =>
        await db.Users.Where(u => u.Id == id).ExecuteDeleteAsync(ct) > 0;
}
