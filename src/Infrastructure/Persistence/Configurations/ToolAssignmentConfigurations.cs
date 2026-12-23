using Domain.Models.Files;
using Domain.Models.DetectedTools;
using Domain.Models.Locations;
using Domain.Models.ToolAssignments;
using Domain.Models.Tools;
using Domain.Models.Users;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class ToolAssignmentConfiguration : IEntityTypeConfiguration<ToolAssignment>
{
    public void Configure(EntityTypeBuilder<ToolAssignment> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new ToolAssignmentId(x));

        builder.Property(x => x.TakenDetectedToolId)
            .HasConversion(x => x.Value, x => new DetectedToolId(x))
            .IsRequired();
        builder.HasOne(x => x.TakenDetectedTool)
            .WithMany()
            .HasForeignKey(x => x.TakenDetectedToolId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.ReturnedDetectedToolId)
            .HasConversion(x => x.Value, x => new DetectedToolId(x));
        builder.HasOne(x => x.ReturnedDetectedTool)
            .WithMany()
            .HasForeignKey(x => x.ReturnedDetectedToolId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Property(x => x.IsDamaged)
            .HasDefaultValue(false)
            .IsRequired();
        builder.Property(x => x.DamageNote)
            .HasMaxLength(1000);
        builder.Property(x => x.DamagePhotoFileId)
            .HasConversion(x => x!.Value, x => new StoredFileId(x));
        builder.HasOne(x => x.DamagePhoto)
            .WithMany()
            .HasForeignKey(x => x.DamagePhotoFileId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Property(x => x.ToolId)
            .HasConversion(x => x.Value, x => new ToolId(x))
            .IsRequired();
        builder.HasOne(x => x.Tool)
            .WithMany(x => x.ToolAssignments)
            .HasForeignKey(x => x.ToolId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.UserId)
            .HasConversion(x => x.Value, x => new UserId(x))
            .IsRequired();
        builder.HasOne(x => x.User)
            .WithMany(x => x.ToolAssignments)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.TakenLocationId)
            .HasConversion(x => x.Value, x => new LocationId(x))
            .IsRequired();
        builder.HasOne(x => x.TakenLocation)
            .WithMany(x => x.ToolAssignments)
            .HasForeignKey(x => x.TakenLocationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.ReturnedLocationId)
            .HasConversion(x => x.Value, x => new LocationId(x));
        builder.HasOne(x => x.ReturnedLocation)
            .WithMany()
            .HasForeignKey(x => x.ReturnedLocationId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Property(x => x.TakenAt)
            .HasConversion(new DateTimeUtcConverter())
            .HasDefaultValueSql("timezone('utc', now())")
            .IsRequired();
        builder.Property(x => x.ReturnedAt)
            .HasConversion(new DateTimeUtcConverter());

        builder.Property(x => x.DueAt)
            .HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ReminderSentAt)
            .HasConversion(new DateTimeUtcConverter());

        builder.Property(x => x.CancelledAt)
            .HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.CancelledByUserId)
            .HasConversion(x => x!.Value, x => new UserId(x));
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.CancelledByUserId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.Property(x => x.CancelReason).HasMaxLength(1000);

        builder.Ignore(x => x.IsOverdue);

        // Partial indexes for the hot "active assignment" predicates. The plain
        // FK indexes are re-declared explicitly so EF keeps them alongside the
        // filtered ones (an explicit HasIndex on the same column would otherwise
        // replace the conventional index).
        // Multi-tenancy note: when company_id is added these should be
        // recreated with company_id as the leading column.
        builder.HasIndex(x => x.ToolId, "ix_tool_assignments_tool_id")
            .HasDatabaseName("ix_tool_assignments_tool_id");
        builder.HasIndex(new[] { "ToolId" }, "ix_tool_assignments_tool_id_active")
            .HasDatabaseName("ix_tool_assignments_tool_id_active")
            .IsUnique() // інструмент не може бути виданий двічі
            .HasFilter("returned_at IS NULL");

        builder.HasIndex(x => x.UserId, "ix_tool_assignments_user_id")
            .HasDatabaseName("ix_tool_assignments_user_id");
        builder.HasIndex(new[] { "UserId" }, "ix_tool_assignments_user_id_active")
            .HasDatabaseName("ix_tool_assignments_user_id_active")
            .HasFilter("returned_at IS NULL");

        // DeadlineCheckerJob polls due-soon-without-reminder every 5 minutes.
        // Порція історії «найновіші спершу» без сортування всієї таблиці.
        builder.HasIndex(x => x.TakenAt);

        builder.HasIndex(x => x.DueAt, "ix_tool_assignments_due_reminder_pending")
            .HasDatabaseName("ix_tool_assignments_due_reminder_pending")
            .HasFilter("returned_at IS NULL AND reminder_sent_at IS NULL");
    }
}