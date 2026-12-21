using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Patika.Domain.Entities;

namespace Patika.Infrastructure.Persistence.Configurations;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.HasKey(n => n.Id);

        // Bildirim kutusu: alıcının bildirimleri yeniden eskiye.
        builder.HasIndex(n => new { n.UserId, n.CreatedAt });

        // Alıcı, yapan kişi ya da rota silinince bildirim de silinir.
        builder.HasOne(n => n.User).WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(n => n.Actor).WithMany().HasForeignKey(n => n.ActorId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(n => n.Trail).WithMany().HasForeignKey(n => n.TrailId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(n => n.ActorId); // hesap silinirken cascade için
        builder.HasIndex(n => n.TrailId); // rota silinirken cascade için
    }
}

public class PushTokenConfiguration : IEntityTypeConfiguration<PushToken>
{
    public void Configure(EntityTypeBuilder<PushToken> builder)
    {
        builder.HasKey(p => p.Token);
        builder.Property(p => p.Token).HasMaxLength(200);
        builder.Property(p => p.Language).HasMaxLength(5);
        builder.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(p => p.UserId);
    }
}
