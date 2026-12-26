using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Patika.Domain.Entities;

namespace Patika.Infrastructure.Persistence.Configurations;

public class WalkedStageConfiguration : IEntityTypeConfiguration<WalkedStage>
{
    public void Configure(EntityTypeBuilder<WalkedStage> builder)
    {
        // Birleşik anahtar: aynı etap iki kez işaretlenemez (veritabanı garantisi).
        builder.HasKey(w => new { w.UserId, w.TrailId });

        // Hesap ya da rota silinince işaret de gider.
        builder.HasOne(w => w.User).WithMany().HasForeignKey(w => w.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(w => w.Trail).WithMany().HasForeignKey(w => w.TrailId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(w => w.TrailId); // rota silinirken cascade hızlı bulsun
    }
}
