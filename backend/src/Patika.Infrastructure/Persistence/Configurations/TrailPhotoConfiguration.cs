using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Patika.Domain.Entities;

namespace Patika.Infrastructure.Persistence.Configurations;

public class TrailPhotoConfiguration : IEntityTypeConfiguration<TrailPhoto>
{
    public void Configure(EntityTypeBuilder<TrailPhoto> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Location).HasColumnType("geography (Point, 4326)");

        // Rota silinince (ya da hesap silinince → rotalar) fotoğrafları da veritabanında silinir.
        builder.HasOne(p => p.Trail)
               .WithMany()
               .HasForeignKey(p => p.TrailId)
               .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(p => p.TrailId);

        // Başkasının rotasına eklenen fotoğraf, ekleyenin hesabı silinince onunla birlikte silinir.
        builder.HasOne(p => p.User)
               .WithMany()
               .HasForeignKey(p => p.UserId)
               .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(p => p.UserId);

        builder.HasOne(p => p.Image)
               .WithOne()
               .HasForeignKey<TrailPhotoImage>(i => i.PhotoId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>
/// Resimler veritabanında (bytea). Neden dosya ya da bulut deposu değil? Ücretsiz sunucunun (Render)
/// diski kalıcı değil: her yeniden başlamada silinir. Fotoğraflar küçültüldüğü için (~150-300 KB)
/// ücretsiz veritabanına binlercesi sığar. Büyürse sadece TrailPhotoRepository değişir (ör. S3/R2).
/// </summary>
public class TrailPhotoImageConfiguration : IEntityTypeConfiguration<TrailPhotoImage>
{
    public void Configure(EntityTypeBuilder<TrailPhotoImage> builder)
    {
        builder.ToTable("trail_photo_images");
        builder.HasKey(i => i.PhotoId);
    }
}
