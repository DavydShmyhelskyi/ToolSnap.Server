using Domain.Models.EditPolicy;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class CompanyEditPolicyConfiguration : IEntityTypeConfiguration<CompanyEditPolicy>
{
    public void Configure(EntityTypeBuilder<CompanyEditPolicy> builder)
    {
        builder.ToTable("company_edit_policies");
        builder.HasKey(x => x.CompanyId);
        builder.Property(x => x.CompanyId).ValueGeneratedNever();
    }
}

public class WorkReportEditConfiguration : IEntityTypeConfiguration<WorkReportEdit>
{
    public void Configure(EntityTypeBuilder<WorkReportEdit> builder)
    {
        builder.ToTable("work_report_edits");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.EditedAt).HasConversion(new DateTimeUtcConverter());
        builder.HasIndex(x => x.ReportId);
    }
}
