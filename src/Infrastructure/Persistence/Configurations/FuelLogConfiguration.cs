using Domain.Models.Vehicles;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

using Domain.Models.Files;
using Domain.Models.Users;

public class FuelLogConfiguration : IEntityTypeConfiguration<FuelLog>
{
    public void Configure(EntityTypeBuilder<FuelLog> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new FuelLogId(x));

        builder.Property(x => x.VehicleId)
            .HasConversion(x => x.Value, x => new VehicleId(x))
            .IsRequired();
        builder.HasOne(x => x.Vehicle)
            .WithMany()
            .HasForeignKey(x => x.VehicleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.UserId)
            .HasConversion(x => x.Value, x => new UserId(x))
            .IsRequired();
        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Фото чека обовязкове: без нього підтверджувати нічого.
        builder.Property(x => x.ReceiptFileId)
            .HasConversion(x => x.Value, x => new StoredFileId(x))
            .IsRequired();
        builder.HasOne(x => x.Receipt)
            .WithMany()
            .HasForeignKey(x => x.ReceiptFileId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.ReceiptFileId).IsUnique();

        builder.Property(x => x.FuelKind).HasConversion<int>().IsRequired();
        builder.Property(x => x.Status).HasConversion<int>().IsRequired();

        builder.Property(x => x.Liters).HasColumnType("numeric(10,2)").IsRequired();
        builder.Property(x => x.Amount).HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(x => x.Note).HasColumnType("varchar(1000)");

        builder.Property(x => x.ApprovedBy)
            .HasConversion(x => x!.Value, x => new UserId(x));

        builder.Property(x => x.FueledAt)
            .HasConversion(new DateTimeUtcConverter())
            .IsRequired();
        builder.Property(x => x.ApprovedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.CreatedAt)
            .HasConversion(new DateTimeUtcConverter())
            .HasDefaultValueSql("timezone('utc', now())")
            .IsRequired();

        builder.Ignore(x => x.IsPending);

        builder.HasIndex(x => x.VehicleId, "ix_fuel_logs_vehicle_id");
        // Черга на підтвердження адміністратором.
        builder.HasIndex(x => x.Status, "ix_fuel_logs_pending").HasFilter("status = 0");
    }
}
