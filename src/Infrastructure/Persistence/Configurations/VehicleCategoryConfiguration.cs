using Domain.Models.Vehicles;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class VehicleCategoryConfiguration : IEntityTypeConfiguration<VehicleCategory>
{
    public void Configure(EntityTypeBuilder<VehicleCategory> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new VehicleCategoryId(x));

        builder.Property(x => x.Title)
            .HasColumnType("varchar(255)")
            .IsRequired();

        // Довідники техніки глобальні (без company_id), як і довідники інструменту.
        builder.HasIndex(x => x.Title).IsUnique();

        // Одиниця напрацювання належить категорії: км для дорожньої техніки,
        // мотогодини для спецтехніки, None для причепів.
        builder.Property(x => x.UsageUnit)
            .HasConversion<int>()
            .IsRequired();
    }
}
