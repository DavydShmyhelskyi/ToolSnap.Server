using Domain.Models.ToolInfo;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class ModelConfiguration : IEntityTypeConfiguration<Model>
{
    public void Configure(EntityTypeBuilder<Model> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new ModelId(x));

        builder.Property(x => x.Title)
            .HasColumnType("varchar(255)")
            .IsRequired();

        // Globally unique model title (matches CreateModelCommand's check; Gemini
        // and mobile resolve models by bare title). If per-brand uniqueness is
        // ever wanted instead, switch to a composite unique (BrandId, Title).
        builder.HasIndex(x => x.Title).IsUnique();

        builder.Property(x => x.BrandId)
            .HasConversion(x => x!.Value, x => new BrandId(x));

        builder.HasOne(x => x.Brand)
            .WithMany(b => b.Models)
            .HasForeignKey(x => x.BrandId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
