using Domain.Models.Files;
using Domain.Models.ToolLiabilities;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class ToolLiabilityClaimConfiguration : IEntityTypeConfiguration<ToolLiabilityClaim>
{
    public void Configure(EntityTypeBuilder<ToolLiabilityClaim> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new ToolLiabilityClaimId(x));

        builder.Property(x => x.ToolLiabilityId)
            .HasConversion(x => x.Value, x => new ToolLiabilityId(x))
            .IsRequired();
        // Заявка не має сенсу без боргу, якого стосується.
        builder.HasOne<ToolLiability>()
            .WithMany(x => x.Claims)
            .HasForeignKey(x => x.ToolLiabilityId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(x => x.ReceiptFileId)
            .HasConversion(x => x.Value, x => new StoredFileId(x))
            .IsRequired();
        builder.HasOne(x => x.Receipt)
            .WithMany()
            .HasForeignKey(x => x.ReceiptFileId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.ReceiptFileId).IsUnique();

        builder.Property(x => x.Description)
            .HasColumnType("varchar(1000)")
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.SubmittedAt)
            .HasConversion(new DateTimeUtcConverter())
            .IsRequired();

        builder.Property(x => x.ResolvedAt)
            .HasConversion(new DateTimeUtcConverter());

        builder.Property(x => x.ResolutionNote)
            .HasColumnType("varchar(1000)");

        builder.Ignore(x => x.IsPending);

        builder.HasIndex(x => x.ToolLiabilityId, "ix_tool_liability_claims_tool_liability_id")
            .HasDatabaseName("ix_tool_liability_claims_tool_liability_id");

        // Не більше однієї заявки на розгляді для одного боргу.
        builder.HasIndex(x => x.ToolLiabilityId, "ix_tool_liability_claims_pending")
            .HasDatabaseName("ix_tool_liability_claims_pending")
            .HasFilter("status = 0")
            .IsUnique();
    }
}
