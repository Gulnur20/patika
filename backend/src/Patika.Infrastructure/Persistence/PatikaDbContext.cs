using Microsoft.EntityFrameworkCore;
using Patika.Domain.Entities;

namespace Patika.Infrastructure.Persistence;

public class PatikaDbContext(DbContextOptions<PatikaDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Trail> Trails => Set<Trail>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Veritabanında PostGIS eklentisinin açık olmasını garanti eder.
        modelBuilder.HasPostgresExtension("postgis");

        // Configurations klasöründeki tüm tablo ayarlarını otomatik yükler.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PatikaDbContext).Assembly);
    }
}
