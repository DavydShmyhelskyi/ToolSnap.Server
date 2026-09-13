using Domain.Models.Vehicles;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new VehicleId(x));

        // Категорія й бренд - через модель, власних колонок немає (3НФ).
        builder.Property(x => x.VehicleModelId)
            .HasConversion(x => x.Value, x => new VehicleModelId(x))
            .IsRequired();
        builder.HasOne(x => x.Model)
            .WithMany(m => m.Vehicles)
            .HasForeignKey(x => x.VehicleModelId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.VehicleStatusId)
            .HasConversion(x => x.Value, x => new VehicleStatusId(x))
            .IsRequired();
        builder.HasOne(x => x.Status)
            .WithMany(s => s.Vehicles)
            .HasForeignKey(x => x.VehicleStatusId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Ignore(x => x.VehicleCategoryId);
        builder.Ignore(x => x.VehicleBrandId);

        builder.Property(x => x.PlateNumber).HasColumnType("varchar(32)");
        builder.Property(x => x.Vin).HasColumnType("varchar(32)");
        builder.Property(x => x.YearMade);

        builder.Property(x => x.Price)
            .HasColumnType("numeric(18,2)")
            .HasDefaultValue(0m)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasConversion(new DateTimeUtcConverter())
            .HasDefaultValueSql("timezone('utc', now())")
            .IsRequired();

        // Номер і VIN унікальні в межах компанії, але лише коли заповнені:
        // у спецтехніки їх може не бути.
        builder.HasIndex(new[] { "CompanyId", "PlateNumber" }, "ux_vehicles_company_plate")
            .IsUnique()
            .HasFilter("plate_number IS NOT NULL");

        builder.HasIndex(new[] { "CompanyId", "Vin" }, "ux_vehicles_company_vin")
            .IsUnique()
            .HasFilter("vin IS NOT NULL");

        // Пошук за частиною номера (ILIKE '%...%').
        builder.HasIndex(x => x.PlateNumber, "ix_vehicles_plate_number");
        builder.HasIndex(x => x.VehicleModelId, "ix_vehicles_model_id");
        builder.HasIndex(x => x.VehicleStatusId, "ix_vehicles_status_id");
    }
}
