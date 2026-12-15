using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Patika.Domain.Entities;

namespace Patika.Infrastructure.Persistence.Configurations;

public class TrailConfiguration : IEntityTypeConfiguration<Trail>
{
    public void Configure(EntityTypeBuilder<Trail> builder)
    {
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Title).HasMaxLength(120).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(2000);
        builder.Property(t => t.Difficulty).HasConversion<string>().HasMaxLength(20);

        // "geography" tipi: Dünya'yı yuvarlak kabul eder, mesafeleri METRE cinsinden hesaplar.
        // 4326 = GPS'in kullandığı koordinat sistemi (WGS 84, enlem/boylam).
        builder.Property(t => t.Path).HasColumnType("geography (LineStringZ, 4326)");
        builder.Property(t => t.StartPoint).HasColumnType("geography (Point, 4326)");

        // GiST indeksi: "10 km içindekiler" sorgusunu tüm tabloyu taramadan, hızlıca yapar.
        builder.HasIndex(t => t.StartPoint).HasMethod("gist");

        builder.HasIndex(t => t.UserId);
        builder.HasOne(t => t.User)
               .WithMany(u => u.Trails)
               .HasForeignKey(t => t.UserId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
