using Domain.Models.Developer;
using Domain.Models.Files;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class DeveloperGrantConfiguration : IEntityTypeConfiguration<DeveloperGrant>
{
    public void Configure(EntityTypeBuilder<DeveloperGrant> builder)
    {
        builder.ToTable("developer_grants");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.CodeId).HasColumnType("varchar(12)").IsRequired();
        builder.Property(x => x.CodeHash).HasColumnType("varchar(64)").IsRequired();
        builder.Property(x => x.Permissions).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ActivatedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ExpiresAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.RevokedAt).HasConversion(new DateTimeUtcConverter());
        builder.HasIndex(x => x.CodeId).IsUnique();
        builder.HasIndex(x => x.CompanyId);
        builder.HasIndex(x => x.DeveloperUserId);
    }
}

public class DeveloperAuditConfiguration : IEntityTypeConfiguration<DeveloperAudit>
{
    public void Configure(EntityTypeBuilder<DeveloperAudit> builder)
    {
        builder.ToTable("developer_audit");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Method).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.Path).HasMaxLength(500).IsRequired();
        builder.Property(x => x.At).HasConversion(new DateTimeUtcConverter());
        builder.HasIndex(x => new { x.CompanyId, x.At });
    }
}

public class DeveloperRequestConfiguration : IEntityTypeConfiguration<DeveloperRequest>
{
    public void Configure(EntityTypeBuilder<DeveloperRequest> builder)
    {
        builder.ToTable("developer_requests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Type).HasColumnType("varchar(20)").IsRequired();
        builder.Property(x => x.Text).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.Status).HasColumnType("varchar(20)").IsRequired();
        builder.Property(x => x.FileId).HasConversion(x => x!.Value, x => new StoredFileId(x));
        builder.HasOne(x => x.File).WithMany().HasForeignKey(x => x.FileId).OnDelete(DeleteBehavior.SetNull);
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.UpdatedAt).HasConversion(new DateTimeUtcConverter());
    }
}
