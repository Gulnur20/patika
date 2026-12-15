using Microsoft.EntityFrameworkCore;
using Patika.Domain.Entities;

namespace Patika.Infrastructure.Persistence;

/// <summary>
/// Sadece geliştirme ortamında çalışır: veritabanını günceller ve
/// giriş sistemi (Adım 9) gelene kadar kullanılacak demo kullanıcıyı ekler.
/// </summary>
public static class DevDataSeeder
{
    public static readonly Guid DemoUserId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    public static async Task SeedAsync(PatikaDbContext db, CancellationToken ct = default)
    {
        await db.Database.MigrateAsync(ct);

        if (!await db.Users.AnyAsync(u => u.Id == DemoUserId, ct))
        {
            db.Users.Add(new User
            {
                Id = DemoUserId,
                UserName = "demo",
                Email = "demo@patika.local",
                PasswordHash = "-" // giriş yapılamaz; Adım 9'da gerçek kullanıcılar gelecek
            });
            await db.SaveChangesAsync(ct);
        }
    }
}
