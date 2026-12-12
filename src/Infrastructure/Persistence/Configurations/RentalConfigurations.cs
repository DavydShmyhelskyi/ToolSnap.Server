using Domain.Models.Files;
using Domain.Models.Rentals;
using Domain.Models.Tools;
using Domain.Models.Users;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class RenterConfiguration : IEntityTypeConfiguration<Renter>
{
    public void Configure(EntityTypeBuilder<Renter> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Name).HasMaxLength(255).IsRequired();
        // Шифротекст довший за сам телефон чи документ.
        builder.Property(x => x.Phone).HasColumnType("text");
        builder.Property(x => x.DocumentNote).HasColumnType("text");
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
    }
}

public class RentalConfiguration : IEntityTypeConfiguration<Rental>
{
    public void Configure(EntityTypeBuilder<Rental> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.HasOne(x => x.Renter)
            .WithMany()
            .HasForeignKey(x => x.RenterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.CreatedBy)
            .HasConversion(x => x.Value, x => new UserId(x))
            .IsRequired();
        builder.HasOne(x => x.Creator)
            .WithMany()
            .HasForeignKey(x => x.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.StartsAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.DueAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ClosedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.Deposit).HasColumnType("numeric(18,2)");
        builder.Property(x => x.Status).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.Note).HasMaxLength(1000);

        builder.HasMany(x => x.Items).WithOne(x => x.Rental).HasForeignKey(x => x.RentalId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Payments).WithOne(x => x.Rental).HasForeignKey(x => x.RentalId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.RenterId);

        builder.ToTable(t => t.HasCheckConstraint("ck_rentals_due_after_start", "due_at > starts_at"));
    }
}

public class RentalItemConfiguration : IEntityTypeConfiguration<RentalItem>
{
    public void Configure(EntityTypeBuilder<RentalItem> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.ToolId)
            .HasConversion(x => x.Value, x => new ToolId(x))
            .IsRequired();
        builder.HasOne(x => x.Tool)
            .WithMany()
            .HasForeignKey(x => x.ToolId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.DailyPrice).HasColumnType("numeric(18,2)");
        builder.Property(x => x.HandedOverAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ReturnedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.DamageNote).HasMaxLength(1000);

        builder.Property(x => x.HandedOverPhotoFileId)
            .HasConversion(x => x!.Value, x => new StoredFileId(x));
        builder.HasOne<StoredFile>().WithMany().HasForeignKey(x => x.HandedOverPhotoFileId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.Property(x => x.ReturnedPhotoFileId)
            .HasConversion(x => x!.Value, x => new StoredFileId(x));
        builder.HasOne<StoredFile>().WithMany().HasForeignKey(x => x.ReturnedPhotoFileId)
            .OnDelete(DeleteBehavior.SetNull);

        // Інструмент не може бути водночас у двох незакритих орендах.
        builder.HasIndex(x => x.ToolId)
            .HasDatabaseName("ix_rental_items_tool_id_open")
            .HasFilter("returned_at IS NULL")
            .IsUnique();
    }
}

public class RentalPaymentConfiguration : IEntityTypeConfiguration<RentalPayment>
{
    public void Configure(EntityTypeBuilder<RentalPayment> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Amount).HasColumnType("numeric(18,2)");
        builder.Property(x => x.Kind).HasColumnType("varchar(15)").IsRequired();
        builder.Property(x => x.PaidAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.Note).HasMaxLength(1000);
        builder.Property(x => x.RecordedBy)
            .HasConversion(x => x.Value, x => new UserId(x))
            .IsRequired();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.RecordedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.PaidAt);
    }
}
