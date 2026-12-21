using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Patika.Application.Lists;
using Patika.Domain.Entities;

namespace Patika.Infrastructure.Persistence.Configurations;

public class TrailListConfiguration : IEntityTypeConfiguration<TrailList>
{
    public void Configure(EntityTypeBuilder<TrailList> builder)
    {
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Title).HasMaxLength(TrailListRules.MaxTitleLength).IsRequired();
        builder.Property(l => l.Description).HasMaxLength(TrailListRules.MaxDescriptionLength);

        // "Listelerim", son güncellenen önce.
        builder.HasIndex(l => new { l.UserId, l.UpdatedAt });
        builder.HasOne(l => l.User).WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class TrailListItemConfiguration : IEntityTypeConfiguration<TrailListItem>
{
    public void Configure(EntityTypeBuilder<TrailListItem> builder)
    {
        // Bir rota bir listede bir kez.
        builder.HasKey(i => new { i.ListId, i.TrailId });
        builder.HasIndex(i => new { i.ListId, i.AddedAt });

        // Liste ya da rota silinince kayıt da silinir.
        builder.HasOne(i => i.List).WithMany(l => l.Items).HasForeignKey(i => i.ListId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(i => i.Trail).WithMany().HasForeignKey(i => i.TrailId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(i => i.TrailId); // rota silinirken cascade için
    }
}
