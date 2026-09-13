using Domain.Models.DetectedTools;
using Domain.Models.PhotoSessions;
using Domain.Models.ToolInfo;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class DetectedToolConfiguration : IEntityTypeConfiguration<DetectedTool>
{
    public void Configure(EntityTypeBuilder<DetectedTool> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new DetectedToolId(x));

        builder.Property(x => x.PhotoSessionId)
            .HasConversion(x => x.Value, x => new PhotoSessionId(x))
            .IsRequired();
        builder.HasOne(x => x.PhotoSession)
            .WithMany(x => x.DetectedTools)
            .HasForeignKey(x => x.PhotoSessionId)
            .OnDelete(DeleteBehavior.Restrict);

        // Резолв детекції в каталог: тип і бренд читаються через Model.
        builder.Property(x => x.ModelId)
            .HasConversion(x => x!.Value, x => new ModelId(x));
        builder.HasOne(x => x.Model)
            .WithMany(x => x.DetectedTools)
            .HasForeignKey(x => x.ModelId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Ignore(x => x.ToolTypeId);
        builder.Ignore(x => x.BrandId);

        // Сира відповідь Gemini (до резолву) — текст, не FK.
        builder.Property(x => x.TypeText)
            .HasColumnType("varchar(255)");
        builder.Property(x => x.BrandText)
            .HasColumnType("varchar(255)");
        builder.Property(x => x.ModelText)
            .HasColumnType("varchar(500)");

        builder.Property(x => x.SerialNumber)
            .HasColumnType("varchar(255)");

        builder.Property(x => x.Confidence)
            .IsRequired();

        builder.Property(x => x.RedFlagged)
            .IsRequired();

        builder.HasIndex(x => x.ModelId)
            .HasDatabaseName("ix_detected_tools_model_id");
    }
}
