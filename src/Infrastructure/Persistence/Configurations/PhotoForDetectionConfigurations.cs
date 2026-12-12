using Domain.Models.Files;
using Domain.Models.PhotoSessions;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Text;

namespace Infrastructure.Persistence.Configurations;

public class PhotoForDetectionConfiguration : IEntityTypeConfiguration<PhotoForDetection>
{
    public void Configure(EntityTypeBuilder<PhotoForDetection> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Kind).HasColumnType("varchar(20)");
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new PhotoForDetectionId(x));

        // Назва файлу і шлях - у files; тут лише посилання 1:1.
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

        builder.Property(x => x.PhotoSessionId)
            .HasConversion(x => x.Value, x => new PhotoSessionId(x))
            .IsRequired();
        builder.HasOne(x => x.PhotoSession)
            .WithMany(x => x.PhotosForDetection)
            .HasForeignKey(x => x.PhotoSessionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
