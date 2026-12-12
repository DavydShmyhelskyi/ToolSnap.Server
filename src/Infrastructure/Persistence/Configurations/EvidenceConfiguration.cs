using Domain.Models.Evidence;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class ActionEvidenceConfiguration : IEntityTypeConfiguration<ActionEvidence>
{
    public void Configure(EntityTypeBuilder<ActionEvidence> builder)
    {
        builder.ToTable("action_evidence");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.SubjectType).HasColumnType("varchar(30)").IsRequired();
        builder.Property(x => x.Action).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.ClientAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ReceivedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.UsageValue).HasPrecision(12, 1);
        builder.HasIndex(x => new { x.SubjectType, x.SubjectId });
    }
}

public class AttentionFlagConfiguration : IEntityTypeConfiguration<AttentionFlag>
{
    public void Configure(EntityTypeBuilder<AttentionFlag> builder)
    {
        builder.ToTable("attention_flags");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.SubjectType).HasColumnType("varchar(30)").IsRequired();
        builder.Property(x => x.Action).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.Code).HasColumnType("varchar(30)").IsRequired();
        builder.Property(x => x.Severity).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.Details).HasMaxLength(500);
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ReviewedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ReviewComment).HasMaxLength(1000);
        builder.HasIndex(x => new { x.SubjectType, x.SubjectId });
        builder.HasIndex(x => new { x.CompanyId, x.ReviewedAt });
    }
}
