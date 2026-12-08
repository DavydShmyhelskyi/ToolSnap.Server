using Domain.Models.ToolAssignments;
using Domain.Models.ToolTransfers;
using Domain.Models.Users;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class ToolTransferConfiguration : IEntityTypeConfiguration<ToolTransfer>
{
    public void Configure(EntityTypeBuilder<ToolTransfer> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new ToolTransferId(x));

        // tool_id прибрано: інструмент відомий через призначення (3НФ).
        builder.Property(x => x.ToolAssignmentId)
            .HasConversion(x => x.Value, x => new ToolAssignmentId(x))
            .IsRequired();
        builder.HasOne(x => x.ToolAssignment)
            .WithMany()
            .HasForeignKey(x => x.ToolAssignmentId)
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

        builder.Property(x => x.Status)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.InitiatedAt)
            .HasConversion(new DateTimeUtcConverter())
            .HasDefaultValueSql("timezone('utc', now())")
            .IsRequired();

        builder.Property(x => x.RespondedAt)
            .HasConversion(new DateTimeUtcConverter());

        builder.HasIndex(x => x.ToolAssignmentId, "ix_tool_transfers_tool_assignment_id")
            .HasDatabaseName("ix_tool_transfers_tool_assignment_id");
        // Одна видача — не більше однієї передачі, що очікує (status 0 = Pending).
        builder.HasIndex(new[] { "ToolAssignmentId" }, "ux_tool_transfers_pending")
            .HasDatabaseName("ux_tool_transfers_pending")
            .IsUnique()
            .HasFilter("status = 0");
        builder.HasIndex(new[] { "ToUserId", "Status" }, "ix_tool_transfers_inbox")
            .HasDatabaseName("ix_tool_transfers_inbox");
    }
}
