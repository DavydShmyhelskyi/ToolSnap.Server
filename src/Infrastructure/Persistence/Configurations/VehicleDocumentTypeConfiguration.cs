using Domain.Models.Vehicles;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class VehicleDocumentTypeConfiguration : IEntityTypeConfiguration<VehicleDocumentType>
{
    public void Configure(EntityTypeBuilder<VehicleDocumentType> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new VehicleDocumentTypeId(x));

        builder.Property(x => x.Title)
            .HasColumnType("varchar(255)")
            .IsRequired();

        // Довідники техніки глобальні (без company_id), як і довідники інструменту.
        builder.HasIndex(x => x.Title).IsUnique();
    }
}
