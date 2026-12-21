using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Patika.Domain.Entities;

namespace Patika.Infrastructure.Persistence.Configurations;

public class EmailCodeConfiguration : IEntityTypeConfiguration<EmailCode>
{
    public void Configure(EntityTypeBuilder<EmailCode> builder)
    {
        // Kullanıcı başına amaç başına tek kod: anahtarın kendisi bu ikili.
        builder.HasKey(c => new { c.UserId, c.Purpose });
        builder.Property(c => c.CodeHash).HasMaxLength(64).IsRequired();

        // Hesap silinince kodları da silinir.
        builder.HasOne(c => c.User)
               .WithMany()
               .HasForeignKey(c => c.UserId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
