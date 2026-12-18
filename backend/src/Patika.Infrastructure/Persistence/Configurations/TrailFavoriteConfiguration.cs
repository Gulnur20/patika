using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Patika.Domain.Entities;

namespace Patika.Infrastructure.Persistence.Configurations;

public class TrailFavoriteConfiguration : IEntityTypeConfiguration<TrailFavorite>
{
    public void Configure(EntityTypeBuilder<TrailFavorite> builder)
    {
        // Birleşik anahtar: aynı kullanıcı aynı rotayı iki kez ekleyemez (veritabanı garantisi).
        builder.HasKey(f => new { f.UserId, f.TrailId });

        // Hesap ya da rota silinince favori kaydı da gider.
        builder.HasOne(f => f.User)
               .WithMany()
               .HasForeignKey(f => f.UserId)
               .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(f => f.Trail)
               .WithMany()
               .HasForeignKey(f => f.TrailId)
               .OnDelete(DeleteBehavior.Cascade);

        // "Favorilerim, son eklenen önce" listesi için. (UserId zaten anahtarın başında ama sıralama için CreatedAt da lazım.)
        builder.HasIndex(f => new { f.UserId, f.CreatedAt });
        // Rota silinirken cascade'in favorileri hızlı bulması için.
        builder.HasIndex(f => f.TrailId);
    }
}
