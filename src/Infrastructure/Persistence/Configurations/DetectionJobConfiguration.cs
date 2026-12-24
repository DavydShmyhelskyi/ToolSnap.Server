using Domain.Models.Companies;
using Domain.Models.Detection;
using Domain.Models.PhotoSessions;
using Domain.Models.Users;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class DetectionJobConfiguration : IEntityTypeConfiguration<DetectionJob>
{
    public void Configure(EntityTypeBuilder<DetectionJob> builder)
    {
        builder.ToTable("detection_jobs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.UserId).HasConversion(x => x.Value, x => new UserId(x));
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.Property(x => x.PhotoSessionId).HasConversion(x => x.Value, x => new PhotoSessionId(x));
        builder.HasOne<PhotoSession>().WithMany().HasForeignKey(x => x.PhotoSessionId).OnDelete(DeleteBehavior.Cascade);
        // Одна сесія зйомки — одне завдання: повторний запит не створює другого платного виклику.
        builder.HasIndex(x => x.PhotoSessionId).IsUnique();

        builder.Property(x => x.Status).HasColumnType("varchar(12)").IsRequired();
        builder.Property(x => x.Result).HasColumnType("jsonb");
        builder.Property(x => x.Error).HasColumnType("varchar(500)");
        builder.Property(x => x.ImagesHash).HasColumnType("varchar(64)");

        builder.Property(x => x.NextAttemptAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.LockedUntil).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.FinishedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ResultSeenAt).HasConversion(new DateTimeUtcConverter());

        builder.Ignore(x => x.IsFinished);

        // Захоплення черги й денний ліміт.
        builder.HasIndex(x => new { x.Status, x.NextAttemptAt });
        builder.HasIndex(x => new { x.CompanyId, x.CreatedAt });
        builder.HasIndex(x => x.ImagesHash);
    }
}

public class AiCallConfiguration : IEntityTypeConfiguration<AiCall>
{
    public void Configure(EntityTypeBuilder<AiCall> builder)
    {
        builder.ToTable("ai_calls");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());

        builder.HasIndex(x => new { x.CompanyId, x.CreatedAt });
        builder.HasIndex(x => x.SubjectId);
    }
}

public class CompanyDetectionLimitConfiguration : IEntityTypeConfiguration<CompanyDetectionLimit>
{
    public void Configure(EntityTypeBuilder<CompanyDetectionLimit> builder)
    {
        builder.ToTable("company_detection_limits");
        builder.HasKey(x => x.CompanyId);
        builder.Property(x => x.CompanyId).ValueGeneratedNever();
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    public void Configure(EntityTypeBuilder<SystemSetting> builder)
    {
        builder.ToTable("system_settings");
        builder.HasKey(x => x.Key);
        builder.Property(x => x.Key).HasColumnType("varchar(100)");
        builder.Property(x => x.Value).HasColumnType("varchar(500)").IsRequired();
        builder.Property(x => x.UpdatedAt).HasConversion(new DateTimeUtcConverter());
    }
}
