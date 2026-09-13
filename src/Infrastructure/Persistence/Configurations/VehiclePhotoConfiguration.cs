using Domain.Models.Vehicles;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

using Domain.Models.Files;
using Domain.Models.ToolPhotos;

public class VehiclePhotoConfiguration : IEntityTypeConfiguration<VehiclePhoto>
{
    public void Configure(EntityTypeBuilder<VehiclePhoto> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new VehiclePhotoId(x));

        builder.Property(x => x.VehicleId)
            .HasConversion(x => x.Value, x => new VehicleId(x))
            .IsRequired();
        builder.HasOne(x => x.Vehicle)
            .WithMany(v => v.Photos)
            .HasForeignKey(x => x.VehicleId)
            .OnDelete(DeleteBehavior.Restrict);

        // Тип фото - спільний довідник photo_types (той самий, що в інструменту).
        builder.Property(x => x.PhotoTypeId)
            .HasConversion(x => x.Value, x => new PhotoTypeId(x))
            .IsRequired();
        builder.HasOne(x => x.PhotoType)
            .WithMany()
            .HasForeignKey(x => x.PhotoTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.FileId)
            .HasConversion(x => x.Value, x => new StoredFileId(x))
            .IsRequired();
        builder.HasOne(x => x.File)
            .WithMany()
            .HasForeignKey(x => x.FileId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.FileId).IsUnique();

        builder.Property(x => x.UploadDate)
            .HasConversion(new DateTimeUtcConverter())
            .HasDefaultValueSql("timezone('utc', now())")
            .IsRequired();

        builder.HasIndex(x => x.VehicleId, "ix_vehicle_photos_vehicle_id");
    }
}
