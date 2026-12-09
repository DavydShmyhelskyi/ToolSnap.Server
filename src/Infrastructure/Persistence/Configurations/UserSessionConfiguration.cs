using Domain.Models.Users;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
    public void Configure(EntityTypeBuilder<UserSession> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasConversion(x => x.Value, x => new UserSessionId(x));
        builder.Property(x => x.UserId).HasConversion(x => x.Value, x => new UserId(x));

        builder.Property(x => x.Client).HasColumnType("varchar(20)").IsRequired();
        builder.Property(x => x.DeviceName).HasColumnType("varchar(200)");

        // Паралельні оновлення однієї сесії не затирають одне одного мовчки.
        builder.Property(x => x.TokenHash).HasColumnType("varchar(64)").IsRequired().IsConcurrencyToken();
        builder.Property(x => x.PreviousTokenHash).HasColumnType("varchar(64)");

        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.LastUsedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ExpiresAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.RevokedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.Disabled).HasDefaultValue(false);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.HasIndex(x => x.PreviousTokenHash);
    }
}
