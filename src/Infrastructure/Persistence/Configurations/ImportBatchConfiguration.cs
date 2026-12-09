using Domain.Models.Imports;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class ImportBatchConfiguration : IEntityTypeConfiguration<ImportBatch>
{
    public void Configure(EntityTypeBuilder<ImportBatch> builder)
    {
        builder.ToTable("import_batches");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Type).HasColumnType("varchar(32)").IsRequired();
        builder.Property(x => x.FileHash).HasColumnType("char(64)").IsRequired();
        builder.Property(x => x.Mode).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());

        // Той самий файл тієї ж компанії для того самого типу вдруге не імпортується.
        builder.HasIndex(x => new { x.CompanyId, x.Type, x.FileHash }).IsUnique();
    }
}
