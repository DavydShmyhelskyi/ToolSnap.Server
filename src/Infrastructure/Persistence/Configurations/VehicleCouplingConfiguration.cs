using Domain.Models.Vehicles;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class VehicleCouplingConfiguration : IEntityTypeConfiguration<VehicleCoupling>
{
    public void Configure(EntityTypeBuilder<VehicleCoupling> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new VehicleCouplingId(x));

        builder.Property(x => x.TractorVehicleId)
            .HasConversion(x => x.Value, x => new VehicleId(x))
            .IsRequired();
        builder.HasOne(x => x.Tractor)
            .WithMany()
            .HasForeignKey(x => x.TractorVehicleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.TrailerVehicleId)
            .HasConversion(x => x.Value, x => new VehicleId(x))
            .IsRequired();
        builder.HasOne(x => x.Trailer)
            .WithMany()
            .HasForeignKey(x => x.TrailerVehicleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.CoupledAt)
            .HasConversion(new DateTimeUtcConverter())
            .HasDefaultValueSql("timezone('utc', now())")
            .IsRequired();
        builder.Property(x => x.UncoupledAt).HasConversion(new DateTimeUtcConverter());

        builder.Ignore(x => x.IsActive);

        // Тягач тягне один причіп, причіп зчеплений з одним тягачем - але лише
        // поки зчіпка активна; історія лишається.
        builder.HasIndex(x => x.TractorVehicleId, "ux_vehicle_couplings_tractor_active")
            .IsUnique()
            .HasFilter("uncoupled_at IS NULL");

        builder.HasIndex(x => x.TrailerVehicleId, "ux_vehicle_couplings_trailer_active")
            .IsUnique()
            .HasFilter("uncoupled_at IS NULL");
    }
}
