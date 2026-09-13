using Domain.Models.Files;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class StoredFileConfiguration : IEntityTypeConfiguration<StoredFile>
{
    public void Configure(EntityTypeBuilder<StoredFile> builder)
    {
        // Таблиця називається files (клас - StoredFile, щоб не плутати з System.IO.File).
        builder.ToTable("files");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new StoredFileId(x));

        builder.Property(x => x.StorageKey)
            .HasColumnType("varchar(1000)")
            .IsRequired();

        builder.Property(x => x.OriginalName)
            .HasColumnType("varchar(500)")
            .IsRequired();

        builder.Property(x => x.ContentType)
            .HasColumnType("varchar(255)")
            .IsRequired();

        builder.Property(x => x.SizeBytes)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasConversion(new DateTimeUtcConverter())
            .HasDefaultValueSql("timezone('utc', now())")
            .IsRequired();

        builder.HasIndex(x => x.StorageKey).IsUnique();
    }
}
