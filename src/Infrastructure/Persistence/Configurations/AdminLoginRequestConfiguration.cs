using Domain.Models.Users;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class AdminLoginRequestConfiguration : IEntityTypeConfiguration<AdminLoginRequest>
{
    public void Configure(EntityTypeBuilder<AdminLoginRequest> builder)
    {
        builder.ToTable("admin_login_requests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.CodeHash).HasColumnType("varchar(64)").IsRequired();
        builder.Property(x => x.SecretHash).HasColumnType("varchar(64)").IsRequired();
        builder.Property(x => x.Browser).HasColumnType("varchar(120)").IsRequired();
        builder.Property(x => x.Status).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.RequestedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ExpiresAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.DecidedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ApprovedBy)
            .HasConversion(x => x!.Value, x => new UserId(x));

        // Один код — один запит, поки той не втратив чинність: коди не повторюються.
        builder.HasIndex(x => x.CodeHash).IsUnique().HasFilter("status = 'pending'");
        builder.HasIndex(x => x.ExpiresAt);
    }
}
