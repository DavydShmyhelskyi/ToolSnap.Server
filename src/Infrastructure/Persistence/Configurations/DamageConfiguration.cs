using Domain.Models.Damage;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class DamageReportConfiguration : IEntityTypeConfiguration<DamageReport>
{
    public void Configure(EntityTypeBuilder<DamageReport> builder)
    {
        builder.ToTable("damage_reports");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Stage).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.Type).HasColumnType("varchar(20)").IsRequired();
        builder.Property(x => x.Severity).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.Status).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.Payer).HasColumnType("varchar(10)");
        builder.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.Place).HasMaxLength(255);
        builder.Property(x => x.DecisionNote).HasMaxLength(1000);
        builder.Property(x => x.Usage).HasPrecision(12, 1);
        builder.Property(x => x.RepairCost).HasPrecision(12, 2);
        builder.Property(x => x.Amount).HasPrecision(12, 2);
        builder.Property(x => x.OccurredAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ReportedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.PaidAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.DecidedAt).HasConversion(new DateTimeUtcConverter());
        builder.HasIndex(x => x.ToolId);
        builder.HasIndex(x => x.VehicleId);
        builder.HasIndex(x => x.ResponsibleUserId);
        builder.HasIndex(x => new { x.CompanyId, x.Status });
    }
}

public class DamageAcknowledgementConfiguration : IEntityTypeConfiguration<DamageAcknowledgement>
{
    public void Configure(EntityTypeBuilder<DamageAcknowledgement> builder)
    {
        builder.ToTable("damage_acknowledgements");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.At).HasConversion(new DateTimeUtcConverter());
        builder.HasIndex(x => new { x.ReportId, x.UserId }).IsUnique();
    }
}

public class PhotoComparisonConfiguration : IEntityTypeConfiguration<PhotoComparison>
{
    public void Configure(EntityTypeBuilder<PhotoComparison> builder)
    {
        builder.ToTable("photo_comparisons");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Findings).HasColumnType("jsonb");
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
        builder.HasIndex(x => new { x.ReportId, x.BeforeSessionId, x.AfterSessionId }).IsUnique();
        // Денний ліміт рахує перевірки компанії за добу.
        builder.HasIndex(x => new { x.CompanyId, x.CreatedAt });
        builder.HasOne<DamageReport>().WithMany().HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ContourConfiguration : IEntityTypeConfiguration<Contour>
{
    public void Configure(EntityTypeBuilder<Contour> builder)
    {
        builder.ToTable("contours");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Kind).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.Side).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.Title).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Path).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
        builder.HasData(BuiltInContours.All);
    }
}

public class ContourChoiceConfiguration : IEntityTypeConfiguration<ContourChoice>
{
    public void Configure(EntityTypeBuilder<ContourChoice> builder)
    {
        builder.ToTable("contour_choices");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Side).HasColumnType("varchar(10)").IsRequired();
        builder.HasOne<Contour>().WithMany().HasForeignKey(x => x.ContourId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class VehiclePhotoRuleConfiguration : IEntityTypeConfiguration<VehiclePhotoRule>
{
    public void Configure(EntityTypeBuilder<VehiclePhotoRule> builder)
    {
        builder.ToTable("vehicle_photo_rules");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Sides).HasMaxLength(100).IsRequired();
        builder.HasIndex(x => new { x.CompanyId, x.VehicleCategoryId }).IsUnique();
    }
}
