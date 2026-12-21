using Microsoft.EntityFrameworkCore;
using Patika.Application.Abstractions;
using Patika.Domain.Entities;
using Patika.Infrastructure.Persistence;

namespace Patika.Infrastructure.Repositories;

public sealed class EmailCodeRepository(PatikaDbContext db) : IEmailCodeRepository
{
    public Task<EmailCode?> GetAsync(Guid userId, EmailCodePurpose purpose, CancellationToken ct = default) =>
        db.EmailCodes.AsNoTracking().FirstOrDefaultAsync(c => c.UserId == userId && c.Purpose == purpose, ct);

    // Yeni kod eskisinin yerine geçer; deneme sayısı sıfırlanır. Tek SQL, aynı anda iki istekte de tek satır.
    public async Task SaveAsync(EmailCode code, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO email_codes (user_id, purpose, code_hash, created_at, expires_at, failed_attempts)
            VALUES ({code.UserId}, {(int)code.Purpose}, {code.CodeHash}, {code.CreatedAt}, {code.ExpiresAt}, 0)
            ON CONFLICT (user_id, purpose)
            DO UPDATE SET code_hash = EXCLUDED.code_hash, created_at = EXCLUDED.created_at,
                          expires_at = EXCLUDED.expires_at, failed_attempts = 0
            """,
            ct);

    public async Task IncrementFailedAttemptsAsync(Guid userId, EmailCodePurpose purpose, CancellationToken ct = default) =>
        await db.EmailCodes.Where(c => c.UserId == userId && c.Purpose == purpose)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.FailedAttempts, c => c.FailedAttempts + 1), ct);

    public async Task<bool> DeleteAsync(Guid userId, EmailCodePurpose purpose, CancellationToken ct = default) =>
        await db.EmailCodes.Where(c => c.UserId == userId && c.Purpose == purpose).ExecuteDeleteAsync(ct) > 0;
}
