using Domain.Models.Vehicles;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

using Domain.Models.Files;

public class VehicleDocumentConfiguration : IEntityTypeConfiguration<VehicleDocument>
{
    public void Configure(EntityTypeBuilder<VehicleDocument> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new VehicleDocumentId(x));

        builder.Property(x => x.VehicleId)
            .HasConversion(x => x.Value, x => new VehicleId(x))
            .IsRequired();
        builder.HasOne(x => x.Vehicle)
            .WithMany()
            .HasForeignKey(x => x.VehicleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.VehicleDocumentTypeId)
            .HasConversion(x => x.Value, x => new VehicleDocumentTypeId(x))
            .IsRequired();
        builder.HasOne(x => x.DocumentType)
            .WithMany(t => t.Documents)
            .HasForeignKey(x => x.VehicleDocumentTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.Number).HasColumnType("varchar(100)");

        builder.Property(x => x.ValidFrom).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ValidTo).HasConversion(new DateTimeUtcConverter());

        builder.Property(x => x.FileId)
            .HasConversion(x => x!.Value, x => new StoredFileId(x));
        builder.HasOne(x => x.File)
            .WithMany()
            .HasForeignKey(x => x.FileId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Property(x => x.CreatedAt)
            .HasConversion(new DateTimeUtcConverter())
            .HasDefaultValueSql("timezone('utc', now())")
            .IsRequired();

        builder.Ignore(x => x.IsExpired);

        builder.HasIndex(x => x.VehicleId, "ix_vehicle_documents_vehicle_id");
        // Нагадування «спливає строк дії».
        builder.HasIndex(x => x.ValidTo, "ix_vehicle_documents_valid_to");
    }
}
