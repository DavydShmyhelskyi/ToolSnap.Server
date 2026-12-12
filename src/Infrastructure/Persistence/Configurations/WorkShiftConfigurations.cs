using Domain.Models.Locations;
using Domain.Models.Users;
using Domain.Models.WorkTime;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class WorkShiftConfiguration : IEntityTypeConfiguration<WorkShift>
{
    public void Configure(EntityTypeBuilder<WorkShift> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.UserId)
            .HasConversion(x => x.Value, x => new UserId(x))
            .IsRequired();
        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.LocationId)
            .HasConversion(x => x.Value, x => new LocationId(x))
            .IsRequired();
        builder.HasOne(x => x.Location)
            .WithMany()
            .HasForeignKey(x => x.LocationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.StartedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.EndedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.Source).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.Note).HasMaxLength(500);

        builder.HasMany(x => x.Breaks)
            .WithOne(x => x.Shift)
            .HasForeignKey(x => x.ShiftId)
            .OnDelete(DeleteBehavior.Cascade);

        // Не більше однієї відкритої зміни на працівника.
        builder.HasIndex(x => x.UserId)
            .HasDatabaseName("ix_work_shifts_user_id_open")
            .HasFilter("ended_at IS NULL")
            .IsUnique();
        builder.HasIndex(x => new { x.UserId, x.StartedAt });
        builder.HasIndex(x => x.StartedAt);

        builder.ToTable(t => t.HasCheckConstraint(
            "ck_work_shifts_ended_after_started", "ended_at IS NULL OR ended_at > started_at"));
    }
}

public class WorkBreakConfiguration : IEntityTypeConfiguration<WorkBreak>
{
    public void Configure(EntityTypeBuilder<WorkBreak> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.StartedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.EndedAt).HasConversion(new DateTimeUtcConverter());

        // Одна незакінчена перерва на зміну.
        builder.HasIndex(x => x.ShiftId)
            .HasDatabaseName("ix_work_breaks_shift_id_open")
            .HasFilter("ended_at IS NULL")
            .IsUnique();
    }
}

public class WorkShiftEditConfiguration : IEntityTypeConfiguration<WorkShiftEdit>
{
    public void Configure(EntityTypeBuilder<WorkShiftEdit> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.HasOne(x => x.Shift)
            .WithMany()
            .HasForeignKey(x => x.ShiftId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(x => x.EditedBy)
            .HasConversion(x => x.Value, x => new UserId(x))
            .IsRequired();
        builder.HasOne(x => x.Editor)
            .WithMany()
            .HasForeignKey(x => x.EditedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.EditedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.OldStartedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.OldEndedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.NewStartedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.NewEndedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
    }
}
