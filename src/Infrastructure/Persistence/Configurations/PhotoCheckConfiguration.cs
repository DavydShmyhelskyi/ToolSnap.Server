using Domain.Models.PhotoChecks;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class PhotoCheckConfiguration : IEntityTypeConfiguration<PhotoCheck>
{
    public void Configure(EntityTypeBuilder<PhotoCheck> builder)
    {
        builder.ToTable("photo_checks");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.SubjectType).HasColumnType("varchar(30)").IsRequired();
        builder.Property(x => x.Action).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.Status).HasColumnType("varchar(12)").IsRequired();
        builder.Property(x => x.WaitReason).HasColumnType("varchar(12)");
        builder.Property(x => x.SeenTool).HasMaxLength(500);
        builder.Property(x => x.PhotosHash).HasColumnType("varchar(64)");
        builder.Property(x => x.Findings).HasColumnType("jsonb");
        builder.Property(x => x.Decision).HasColumnType("varchar(10)");
        builder.Property(x => x.DecisionNote).HasMaxLength(1000);
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.NextAttemptAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.LockedUntil).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.FinishedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ComparedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.DecidedAt).HasConversion(new DateTimeUtcConverter());

        // Одна дія — одна перевірка: повторна синхронізація другої не створить.
        builder.HasIndex(x => new { x.SubjectType, x.SubjectId, x.Action }).IsUnique();
        builder.HasIndex(x => new { x.Status, x.NextAttemptAt });
        // Денний ліміт рахує порівняння компанії за добу; той самий набір фото шукаємо за хешем.
        builder.HasIndex(x => new { x.CompanyId, x.ComparedAt });
        builder.HasIndex(x => new { x.CompanyId, x.PhotosHash });
    }
}
