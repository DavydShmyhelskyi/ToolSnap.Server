using Domain.Models.Vehicles;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

using Domain.Models.Users;

public class VehicleTransferConfiguration : IEntityTypeConfiguration<VehicleTransfer>
{
    public void Configure(EntityTypeBuilder<VehicleTransfer> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new VehicleTransferId(x));

        // Техніка відома через закріплення - власного vehicle_id немає (3НФ).
        builder.Property(x => x.VehicleAssignmentId)
            .HasConversion(x => x.Value, x => new VehicleAssignmentId(x))
            .IsRequired();
        builder.HasOne(x => x.Assignment)
            .WithMany()
            .HasForeignKey(x => x.VehicleAssignmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.FromUserId)
            .HasConversion(x => x.Value, x => new UserId(x))
            .IsRequired();
        builder.HasOne(x => x.FromUser)
            .WithMany()
            .HasForeignKey(x => x.FromUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.ToUserId)
            .HasConversion(x => x.Value, x => new UserId(x))
            .IsRequired();
        builder.HasOne(x => x.ToUser)
            .WithMany()
            .HasForeignKey(x => x.ToUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.Status).HasConversion<int>().IsRequired();

        builder.Property(x => x.InitiatedAt)
            .HasConversion(new DateTimeUtcConverter())
            .HasDefaultValueSql("timezone('utc', now())")
            .IsRequired();
        builder.Property(x => x.RespondedAt).HasConversion(new DateTimeUtcConverter());

        // Одна відкрита передача на закріплення.
        builder.HasIndex(x => x.VehicleAssignmentId, "ux_vehicle_transfers_pending")
            .IsUnique()
            .HasFilter("status = 0");

        builder.HasIndex(new[] { "ToUserId", "Status" }, "ix_vehicle_transfers_inbox");
    }
}
