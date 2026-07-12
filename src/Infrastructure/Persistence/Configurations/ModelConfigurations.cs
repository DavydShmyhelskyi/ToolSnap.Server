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

        // Model title unique per company (Gemini and mobile resolve models by
        // bare title within one company's catalog). If per-brand uniqueness is
        // ever wanted instead, switch to (CompanyId, BrandId, Title).
        builder.HasIndex("CompanyId", "Title").IsUnique();

        builder.Property(x => x.BrandId)
            .HasConversion(x => x!.Value, x => new BrandId(x));

        builder.HasOne(x => x.Brand)
            .WithMany(b => b.Models)
            .HasForeignKey(x => x.BrandId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
