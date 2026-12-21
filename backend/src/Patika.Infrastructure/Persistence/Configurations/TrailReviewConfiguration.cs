using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Patika.Application.Reviews;
using Patika.Domain.Entities;

namespace Patika.Infrastructure.Persistence.Configurations;

public class TrailReviewConfiguration : IEntityTypeConfiguration<TrailReview>
{
    public void Configure(EntityTypeBuilder<TrailReview> builder)
    {
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Text).HasMaxLength(TrailReviewValidator.MaxTextLength);

        // Veritabanı da 1-5 dışını kabul etmesin (doğrulama atlanırsa bile).
        builder.ToTable(t => t.HasCheckConstraint("ck_trail_reviews_rating", "rating BETWEEN 1 AND 5"));

        // Kullanıcı başına rota başına tek yorum. Aynı anda iki gönderim olsa bile (INSERT ... ON CONFLICT).
        // Sıra (trail_id, user_id): rotanın yorumları da bu indeksle bulunur.
        builder.HasIndex(r => new { r.TrailId, r.UserId }).IsUnique();
        // "Son güncellenen önce" listesi.
        builder.HasIndex(r => new { r.TrailId, r.UpdatedAt });

        // Rota ya da hesap silinince yorumları da silinir.
        builder.HasOne(r => r.Trail)
               .WithMany()
               .HasForeignKey(r => r.TrailId)
               .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(r => r.User)
               .WithMany()
               .HasForeignKey(r => r.UserId)
               .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => r.UserId); // hesap silinirken cascade için
    }
}
