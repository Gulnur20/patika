using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Patika.Application.Points;
using Patika.Domain.Entities;

namespace Patika.Infrastructure.Persistence.Configurations;

public class MapPointConfiguration : IEntityTypeConfiguration<MapPoint>
{
    public void Configure(EntityTypeBuilder<MapPoint> builder)
    {
        builder.HasKey(p => p.OsmRef);
        builder.Property(p => p.OsmRef).HasMaxLength(32);
        builder.Property(p => p.Name).HasMaxLength(MapPointRules.MaxNameLength);
        builder.Property(p => p.Location).HasColumnType("geography (Point, 4326)");
        builder.HasIndex(p => p.Location).HasMethod("gist"); // "rotanın 300 m yakınındakiler" sorgusu için
    }
}
