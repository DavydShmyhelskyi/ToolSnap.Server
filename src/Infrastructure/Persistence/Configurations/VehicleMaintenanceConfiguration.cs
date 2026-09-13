using Domain.Models.Vehicles;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

using Domain.Models.Users;

public class VehicleMaintenanceConfiguration : IEntityTypeConfiguration<VehicleMaintenance>
{
    public void Configure(EntityTypeBuilder<VehicleMaintenance> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new VehicleMaintenanceId(x));

        builder.Property(x => x.VehicleId)
            .HasConversion(x => x.Value, x => new VehicleId(x))
            .IsRequired();
        builder.HasOne(x => x.Vehicle)
            .WithMany()
            .HasForeignKey(x => x.VehicleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.Kind).HasConversion<int>().IsRequired();

        builder.Property(x => x.PerformedAt)
            .HasConversion(new DateTimeUtcConverter())
            .IsRequired();
        builder.Property(x => x.NextDueAt).HasConversion(new DateTimeUtcConverter());

        builder.Property(x => x.Cost)
            .HasColumnType("numeric(18,2)")
            .HasDefaultValue(0m)
            .IsRequired();

        builder.Property(x => x.Note).HasColumnType("varchar(1000)");

        builder.Property(x => x.CreatedBy)
            .HasConversion(x => x!.Value, x => new UserId(x));

        builder.Property(x => x.CreatedAt)
            .HasConversion(new DateTimeUtcConverter())
            .HasDefaultValueSql("timezone('utc', now())")
            .IsRequired();

        builder.HasIndex(x => x.VehicleId, "ix_vehicle_maintenance_vehicle_id");
        builder.HasIndex(x => x.NextDueAt, "ix_vehicle_maintenance_next_due");
    }
}
