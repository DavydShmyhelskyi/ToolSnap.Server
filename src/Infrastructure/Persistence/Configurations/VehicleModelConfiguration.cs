using Domain.Models.Vehicles;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class VehicleModelConfiguration : IEntityTypeConfiguration<VehicleModel>
{
    public void Configure(EntityTypeBuilder<VehicleModel> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new VehicleModelId(x));

        builder.Property(x => x.Title)
            .HasColumnType("varchar(255)")
            .IsRequired();

        // Модель - єдина точка звязку техніки з брендом і категорією.
        builder.Property(x => x.VehicleBrandId)
            .HasConversion(x => x.Value, x => new VehicleBrandId(x))
            .IsRequired();
        builder.HasOne(x => x.Brand)
            .WithMany(b => b.Models)
            .HasForeignKey(x => x.VehicleBrandId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.VehicleCategoryId)
            .HasConversion(x => x.Value, x => new VehicleCategoryId(x))
            .IsRequired();
        builder.HasOne(x => x.Category)
            .WithMany(c => c.Models)
            .HasForeignKey(x => x.VehicleCategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.IsGeneric)
            .HasDefaultValue(false)
            .IsRequired();

        builder.HasIndex(new[] { "VehicleBrandId", "VehicleCategoryId", "Title", "CompanyId" },
                "ux_vehicle_models_brand_category_title")
            .IsUnique()
            .AreNullsDistinct(false);

        // Рівно одна заглушка на пару (бренд, категорія).
        builder.HasIndex(new[] { "VehicleBrandId", "VehicleCategoryId" },
                "ux_vehicle_models_generic")
            .IsUnique()
            .HasFilter("is_generic = true");
    }
}
