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

        // Модель — єдина точка звʼязку з брендом і типом, тому обидва обовʼязкові.
        builder.Property(x => x.BrandId)
            .HasConversion(x => x.Value, x => new BrandId(x))
            .IsRequired();
        builder.HasOne(x => x.Brand)
            .WithMany(b => b.Models)
            .HasForeignKey(x => x.BrandId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.ToolTypeId)
            .HasConversion(x => x.Value, x => new ToolTypeId(x))
            .IsRequired();
        builder.HasOne(x => x.ToolType)
            .WithMany(t => t.Models)
            .HasForeignKey(x => x.ToolTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        // Підтип необов'язковий: історичні моделі могли його не мати.
        builder.Property(x => x.ToolSubtypeId)
            .HasConversion(x => x!.Value, x => new ToolSubtypeId(x));
        builder.HasOne(x => x.ToolSubtype)
            .WithMany(t => t.Models)
            .HasForeignKey(x => x.ToolSubtypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.IsGeneric)
            .HasDefaultValue(false)
            .IsRequired();

        // Назва моделі унікальна в межах (бренд, тип): "gs-180" від Bosch
        // і від Makita — різні моделі. Довідник глобальний, тому без компанії.
        builder.HasIndex(new[] { "BrandId", "ToolTypeId", "Title", "CompanyId" }, "ux_models_brand_type_title")
            .IsUnique()
            .AreNullsDistinct(false);

        // Узагальнена модель — рівно одна на пару (бренд, тип).
        builder.HasIndex(new[] { "BrandId", "ToolTypeId" }, "ux_models_generic_per_type")
            .IsUnique()
            .HasFilter("is_generic = true");

        builder.HasIndex(new[] { "ToolTypeId", "BrandId" }, "ix_models_type_brand");
    }
}
