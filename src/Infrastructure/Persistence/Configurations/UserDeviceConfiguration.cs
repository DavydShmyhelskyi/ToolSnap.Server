using Domain.Models.Users;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class UserDeviceConfiguration : IEntityTypeConfiguration<UserDevice>
{
    public void Configure(EntityTypeBuilder<UserDevice> builder)
    {
        builder.ToTable("user_devices");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.UserId).HasConversion(x => x.Value, x => new UserId(x));
        builder.Property(x => x.SessionId)
            .HasConversion(x => x!.Value, x => new UserSessionId(x));

        // Зашифроване значення; перетворення задає ApplicationDbContext.
        builder.Property(x => x.FcmToken).HasColumnType("text").IsRequired();
        builder.Property(x => x.UpdatedAt).HasConversion(new DateTimeUtcConverter());

        // Шукати за зашифрованим не можна, тому є хеш ідентифікатора. NULL тут лише
        // у перенесених рядків: запуск застосунку заповнює його.
        builder.Property<string?>(ApplicationDbContext.FcmLookup).HasColumnType("varchar(64)");
        builder.HasIndex(ApplicationDbContext.FcmLookup).IsUnique();

        builder.HasIndex(x => x.UserId);
        builder.HasIndex(x => x.SessionId).IsUnique();

        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UserSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
    }
}
