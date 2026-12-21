using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Patika.Application.Conditions;
using Patika.Domain.Entities;

namespace Patika.Infrastructure.Persistence.Configurations;

public class TrailConditionConfiguration : IEntityTypeConfiguration<TrailCondition>
{
    public void Configure(EntityTypeBuilder<TrailCondition> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Note).HasMaxLength(TrailConditionRules.MaxNoteLength);
        builder.Property(c => c.Location).HasColumnType("geography (Point, 4326)");

        // Kullanıcı başına rota başına her türden tek bildirim (INSERT ... ON CONFLICT bu indeksi kullanır).
        builder.HasIndex(c => new { c.TrailId, c.UserId, c.Type }).IsUnique();
        // Rotanın etkin uyarıları: trail_id + bitiş tarihi.
        builder.HasIndex(c => new { c.TrailId, c.ExpiresAt });

        // Rota ya da hesap silinince bildirimleri de silinir.
        builder.HasOne(c => c.Trail)
               .WithMany()
               .HasForeignKey(c => c.TrailId)
               .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(c => c.User)
               .WithMany()
               .HasForeignKey(c => c.UserId)
               .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => c.UserId); // hesap silinirken cascade için
    }
}
