using Microsoft.EntityFrameworkCore;
using Patika.Domain.Entities;

namespace Patika.Infrastructure.Persistence;

public class PatikaDbContext(DbContextOptions<PatikaDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Trail> Trails => Set<Trail>();
    public DbSet<TrailPhoto> TrailPhotos => Set<TrailPhoto>();
    public DbSet<TrailPhotoImage> TrailPhotoImages => Set<TrailPhotoImage>();
    public DbSet<TrailFavorite> TrailFavorites => Set<TrailFavorite>();
    public DbSet<TrailReview> TrailReviews => Set<TrailReview>();
    public DbSet<EmailCode> EmailCodes => Set<EmailCode>();
    public DbSet<TrailCondition> TrailConditions => Set<TrailCondition>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<PushToken> PushTokens => Set<PushToken>();
    public DbSet<TrailList> TrailLists => Set<TrailList>();
    public DbSet<TrailListItem> TrailListItems => Set<TrailListItem>();
    public DbSet<MapPoint> MapPoints => Set<MapPoint>();
    public DbSet<WalkedStage> WalkedStages => Set<WalkedStage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Veritabanında PostGIS eklentisinin açık olmasını garanti eder.
        modelBuilder.HasPostgresExtension("postgis");

        // İsimle arama: pg_trgm = benzerlik (üç harflik parçalar), unaccent = aksan kaldırma (ğ→g, ş→s).
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.HasPostgresExtension("unaccent");
        modelBuilder.HasDbFunction(typeof(PatikaDbFunctions).GetMethod(nameof(PatikaDbFunctions.SearchKey))!)
            .HasName(PatikaDbFunctions.SearchKeySqlName)
            .HasSchema("public");

        // Configurations klasöründeki tüm tablo ayarlarını otomatik yükler.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PatikaDbContext).Assembly);
    }
}
