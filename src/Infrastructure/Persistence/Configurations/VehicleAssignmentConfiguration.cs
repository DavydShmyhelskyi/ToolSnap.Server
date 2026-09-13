using Domain.Models.Vehicles;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

using Domain.Models.Locations;
using Domain.Models.Users;

public class VehicleAssignmentConfiguration : IEntityTypeConfiguration<VehicleAssignment>
{
    public void Configure(EntityTypeBuilder<VehicleAssignment> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new VehicleAssignmentId(x));

        builder.Property(x => x.VehicleId)
            .HasConversion(x => x.Value, x => new VehicleId(x))
            .IsRequired();
        builder.HasOne(x => x.Vehicle)
            .WithMany(v => v.Assignments)
            .HasForeignKey(x => x.VehicleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.UserId)
            .HasConversion(x => x.Value, x => new UserId(x))
            .IsRequired();
        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.TakenLocationId)
            .HasConversion(x => x.Value, x => new LocationId(x))
            .IsRequired();
        builder.HasOne(x => x.TakenLocation)
            .WithMany()
            .HasForeignKey(x => x.TakenLocationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.ReturnedLocationId)
            .HasConversion(x => x!.Value, x => new LocationId(x));
        builder.HasOne(x => x.ReturnedLocation)
            .WithMany()
            .HasForeignKey(x => x.ReturnedLocationId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Property(x => x.TakenAt)
            .HasConversion(new DateTimeUtcConverter())
            .HasDefaultValueSql("timezone('utc', now())")
            .IsRequired();
        builder.Property(x => x.ReturnedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.DueAt).HasConversion(new DateTimeUtcConverter());

        builder.Ignore(x => x.IsOverdue);

        // Одна техніка - одне відкрите закріплення.
        builder.HasIndex(x => x.VehicleId, "ux_vehicle_assignments_active")
            .IsUnique()
            .HasFilter("returned_at IS NULL");

        builder.HasIndex(x => x.UserId, "ix_vehicle_assignments_user_id");
        builder.HasIndex(x => x.DueAt, "ix_vehicle_assignments_due")
            .HasFilter("returned_at IS NULL");
    }
}
