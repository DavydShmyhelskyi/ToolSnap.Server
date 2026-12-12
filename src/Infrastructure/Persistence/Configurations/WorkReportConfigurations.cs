using Domain.Models.Files;
using Domain.Models.Locations;
using Domain.Models.Tools;
using Domain.Models.Users;
using Domain.Models.WorkReports;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class WorkReportConfiguration : IEntityTypeConfiguration<WorkReport>
{
    public void Configure(EntityTypeBuilder<WorkReport> builder)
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

        builder.HasOne<Domain.Models.WorkTime.WorkShift>()
            .WithMany()
            .HasForeignKey(x => x.ShiftId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Property(x => x.ReviewedBy)
            .HasConversion(x => x!.Value, x => new UserId(x));
        builder.HasOne(x => x.Reviewer)
            .WithMany()
            .HasForeignKey(x => x.ReviewedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.Note).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.Status).HasColumnType("varchar(20)").IsRequired();
        builder.Property(x => x.OccurredAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ReviewedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());

        builder.HasMany(x => x.Photos).WithOne(x => x.Report).HasForeignKey(x => x.ReportId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Tools).WithOne(x => x.Report).HasForeignKey(x => x.ReportId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Comments).WithOne(x => x.Report).HasForeignKey(x => x.ReportId)
            .OnDelete(DeleteBehavior.Cascade);

        // Стрічка: за об'єктом і днем, за працівником, за статусом.
        builder.HasIndex(x => new { x.LocationId, x.OccurredAt });
        builder.HasIndex(x => new { x.UserId, x.OccurredAt });
        builder.HasIndex(x => x.Status);
    }
}

public class WorkReportPhotoConfiguration : IEntityTypeConfiguration<WorkReportPhoto>
{
    public void Configure(EntityTypeBuilder<WorkReportPhoto> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.FileId)
            .HasConversion(x => x.Value, x => new StoredFileId(x))
            .IsRequired();
        builder.HasOne(x => x.File)
            .WithMany()
            .HasForeignKey(x => x.FileId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.FileId).IsUnique();
    }
}

public class WorkReportToolConfiguration : IEntityTypeConfiguration<WorkReportTool>
{
    public void Configure(EntityTypeBuilder<WorkReportTool> builder)
    {
        builder.HasKey(x => new { x.ReportId, x.ToolId });
        builder.Property(x => x.ToolId)
            .HasConversion(x => x.Value, x => new ToolId(x))
            .IsRequired();
        builder.HasOne(x => x.Tool)
            .WithMany()
            .HasForeignKey(x => x.ToolId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class WorkReportCommentConfiguration : IEntityTypeConfiguration<WorkReportComment>
{
    public void Configure(EntityTypeBuilder<WorkReportComment> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.AuthorId)
            .HasConversion(x => x.Value, x => new UserId(x))
            .IsRequired();
        builder.HasOne(x => x.Author)
            .WithMany()
            .HasForeignKey(x => x.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Text).HasMaxLength(WorkReportComment.MaxLength).IsRequired();
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
    }
}
