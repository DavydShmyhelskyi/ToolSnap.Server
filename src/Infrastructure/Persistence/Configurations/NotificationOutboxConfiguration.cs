using Domain.Models.Notifications;
using Domain.Models.Users;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class NotificationOutboxConfiguration : IEntityTypeConfiguration<NotificationOutboxItem>
{
    public void Configure(EntityTypeBuilder<NotificationOutboxItem> builder)
    {
        builder.ToTable("notification_outbox");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.UserId).HasConversion(x => x.Value, x => new UserId(x));
        builder.Property(x => x.Kind).HasColumnType("varchar(30)").IsRequired();
        builder.Property(x => x.DedupKey).HasColumnType("varchar(120)").IsRequired();
        builder.Property(x => x.Title).HasColumnType("varchar(200)").IsRequired();
        builder.Property(x => x.Body).HasColumnType("varchar(500)").IsRequired();
        builder.Property(x => x.Route).HasColumnType("varchar(100)").IsRequired();
        builder.Property(x => x.Status).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.LastError).HasColumnType("varchar(300)");

        builder.Property(x => x.NextAttemptAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.SentAt).HasConversion(new DateTimeUtcConverter());

        builder.HasIndex(x => x.DedupKey).IsUnique();
        builder.HasIndex(x => new { x.Status, x.NextAttemptAt });

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
