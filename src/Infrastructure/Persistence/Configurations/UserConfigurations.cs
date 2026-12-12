using Domain.Models.Files;
using Domain.Models.Roles;
using Domain.Models.Users;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.LanguageCode).HasColumnType("varchar(5)");
        builder.Property(x => x.Theme).HasColumnType("varchar(10)");
        builder.Property(x => x.AccentColor).HasColumnType("varchar(7)");
        
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new UserId(x));

        builder.Property(x => x.FullName)
            .HasColumnType("varchar(255)")
            .IsRequired();

        // Шифротекст довший за саму адресу.
        builder.Property(x => x.Email)
            .HasColumnType("text");

        builder.Property(x => x.Phone)
            .HasColumnType("text");

        // Ім'я зберігається вже малими літерами, тож індекс не залежить від регістру.
        builder.Property(x => x.Username)
            .HasColumnType("varchar(32)");
        builder.HasIndex(x => x.Username).IsUnique();

        builder.Property(x => x.MustChangePassword)
            .HasDefaultValue(false);

        builder.Property(x => x.PasswordHash)
            .HasColumnType("varchar(500)")
            .IsRequired();

        builder.Property(x => x.FcmToken)
            .HasColumnType("text");

        builder.Property(x => x.ConfirmedEmail)
            .IsRequired();

        builder.Property(x => x.IsActive)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasConversion(new DateTimeUtcConverter())
            .HasDefaultValueSql("timezone('utc', now())")
            .IsRequired();

        builder.Property(x => x.Latitude);

        builder.Property(x => x.Longitude);

        builder.Property(x => x.RoleId)
            .HasConversion(x => x.Value, x => new RoleId(x))
            .IsRequired();

        builder.Property(x => x.PhotoFileId)
            .HasConversion(x => x!.Value, x => new StoredFileId(x));

        builder.HasOne(x => x.Photo)
            .WithMany()
            .HasForeignKey(x => x.PhotoFileId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.Role)
            .WithMany(x => x.Users)
            .HasForeignKey(x => x.RoleId)
            .OnDelete(DeleteBehavior.Restrict);

        // Унікальність email тримає його індекс пошуку: сама колонка зашифрована
        // з випадковим nonce і двічі однаковою не буває.
        builder.Property<string?>(ApplicationDbContext.EmailLookup)
            .HasColumnType("varchar(64)");
        builder.HasIndex(ApplicationDbContext.EmailLookup).IsUnique();

        builder.Property<string?>(ApplicationDbContext.PhoneLookup)
            .HasColumnType("varchar(64)");
        builder.HasIndex(ApplicationDbContext.PhoneLookup).IsUnique();
    }
}
