using Domain.Models.ToolPhotos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class PhotoTypeConfiguration : IEntityTypeConfiguration<PhotoType>
{
    public void Configure(EntityTypeBuilder<PhotoType> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new PhotoTypeId(x));

        builder.Property(x => x.Title)
            .HasColumnType("varchar(255)")
            .IsRequired();

        // title is the business candidate key (by-title photo lookups rely on it)
        builder.HasIndex(x => x.Title).IsUnique();
    }
}
