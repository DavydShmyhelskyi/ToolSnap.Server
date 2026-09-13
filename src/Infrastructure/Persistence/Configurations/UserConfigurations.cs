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
        
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new UserId(x));

        builder.Property(x => x.FullName)
            .HasColumnType("varchar(255)")
            .IsRequired();

        builder.Property(x => x.Email)
            .HasColumnType("varchar(255)")
            .IsRequired();

        builder.Property(x => x.PasswordHash)
            .HasColumnType("varchar(500)")
            .IsRequired();

        builder.Property(x => x.RefreshToken)
            .HasColumnType("varchar(500)");

        builder.Property(x => x.FcmToken)
            .HasColumnType("varchar(500)");

        builder.Property(x => x.RefreshTokenExpiryTime)
            .HasConversion(new DateTimeUtcConverter());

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

        // Unique constraint for Email
        builder.HasIndex(x => x.Email).IsUnique();
    }
}
