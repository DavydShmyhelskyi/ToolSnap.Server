using Domain.Models.Users;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class EmailChangeRequestConfiguration : IEntityTypeConfiguration<EmailChangeRequest>
{
    public void Configure(EntityTypeBuilder<EmailChangeRequest> builder)
    {
        builder.ToTable("email_change_requests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.UserId).HasConversion(x => x.Value, x => new UserId(x));
        // Шифротекст довший за саму адресу.
        builder.Property(x => x.NewEmail).HasColumnType("text").IsRequired();
        builder.Property(x => x.TokenHash).HasColumnType("varchar(64)").IsRequired();
        builder.Property(x => x.Stamp).HasColumnType("varchar(64)").IsRequired();
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ExpiresAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ClosedAt).HasConversion(new DateTimeUtcConverter());

        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.CreatedAt });

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
