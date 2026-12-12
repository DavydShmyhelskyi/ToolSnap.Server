using Domain.Models.ToolAssignments;
using Domain.Models.ToolLiabilities;
using Domain.Models.Users;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class ToolLiabilityConfiguration : IEntityTypeConfiguration<ToolLiability>
{
    public void Configure(EntityTypeBuilder<ToolLiability> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new ToolLiabilityId(x));

        // tool_id і assigned_at прибрано: інструмент і час видачі читаються
        // через призначення (3НФ).
        builder.Property(x => x.ToolAssignmentId)
            .HasConversion(x => x.Value, x => new ToolAssignmentId(x))
            .IsRequired();
        builder.HasOne(x => x.ToolAssignment)
            .WithMany()
            .HasForeignKey(x => x.ToolAssignmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.UserId)
            .HasConversion(x => x.Value, x => new UserId(x))
            .IsRequired();
        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.PriceAtAssignment)
            .HasColumnType("numeric(18,2)")
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.CompensationAmount)
            .HasColumnType("numeric(18,2)");

        builder.Property(x => x.Note)
            .HasColumnType("varchar(1000)");

        builder.Property(x => x.CreatedAt)
            .HasConversion(new DateTimeUtcConverter())
            .HasDefaultValueSql("timezone('utc', now())")
            .IsRequired();

        builder.Property(x => x.ClosedAt)
            .HasConversion(new DateTimeUtcConverter());

        builder.Ignore(x => x.IsOpen);
        builder.Ignore(x => x.IsDebt);
        builder.Ignore(x => x.LatestClaim);
        builder.Ignore(x => x.PendingClaim);

        builder.HasIndex(x => x.ToolAssignmentId, "ix_tool_liabilities_tool_assignment_id")
            .HasDatabaseName("ix_tool_liabilities_tool_assignment_id");

        // Одна ПОТОЧНА (Open) відповідальність на призначення; невирішені борги попередників
        // можуть лишатися відкритими поряд. Історія 1:N лишається
        // можливою: при передачі старе закривається (Transferred), нове
        // відкривається на нового носія — обидва на тому самому призначенні.
        builder.HasIndex(x => x.ToolAssignmentId, "ix_tool_liabilities_assignment_open")
            .HasDatabaseName("ix_tool_liabilities_assignment_open")
            .HasFilter("closed_at IS NULL AND status = 0")
            .IsUnique();

        builder.HasIndex(x => x.UserId, "ix_tool_liabilities_user_id")
            .HasDatabaseName("ix_tool_liabilities_user_id");
        builder.HasIndex(new[] { "UserId" }, "ix_tool_liabilities_user_id_open")
            .HasDatabaseName("ix_tool_liabilities_user_id_open")
            .HasFilter("closed_at IS NULL");

        // Звіт "борги": пошкоджено/загублено і ще не погашено.
        builder.HasIndex(new[] { "Status" }, "ix_tool_liabilities_debt_open")
            .HasDatabaseName("ix_tool_liabilities_debt_open")
            .HasFilter("closed_at IS NULL AND status IN (3, 4)");
    }
}
