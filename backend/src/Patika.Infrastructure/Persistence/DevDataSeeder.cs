using Microsoft.EntityFrameworkCore;

namespace Patika.Infrastructure.Persistence;

/// <summary>Sadece geliştirme ortamında: uygulama açılırken veritabanını son migration'a getirir.</summary>
public static class DevDataSeeder
{
    public static Task SeedAsync(PatikaDbContext db, CancellationToken ct = default) =>
        db.Database.MigrateAsync(ct);
}
