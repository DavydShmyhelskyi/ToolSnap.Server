using Domain.Models.ToolInfo;
using Domain.Models.Tools;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class ToolConfiguration : IEntityTypeConfiguration<Tool>
{
    public void Configure(EntityTypeBuilder<Tool> builder)
    {
            builder.Property(x => x.Nickname).HasMaxLength(Tool.NicknameLength);
            builder.Property(x => x.NicknameNote).HasMaxLength(Tool.NicknameNoteLength);
            builder.HasIndex(x => new { x.CompanyId, x.Nickname }).IsUnique().HasFilter("nickname IS NOT NULL");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new ToolId(x));

        // Єдиний звʼязок із каталогом. Тип і бренд — через Model, тому ModelId
        // обовʼязковий; інструмент без розпізнаної моделі отримує узагальнену
        // модель свого типу (Model.IsGeneric).
        builder.Property(x => x.ModelId)
            .HasConversion(x => x.Value, x => new ModelId(x))
            .IsRequired();
        builder.HasOne(x => x.Model)
            .WithMany(x => x.Tools)
            .HasForeignKey(x => x.ModelId)
            .OnDelete(DeleteBehavior.Restrict);

        // Обчислювані проєкції — не колонки.
        builder.Ignore(x => x.ToolTypeId);
        builder.Ignore(x => x.BrandId);

        builder.Property(x => x.SerialNumber)
            .HasColumnType("varchar(255)");

        builder.Property(x => x.ToolStatusId)
            .HasConversion(x => x.Value, x => new ToolStatusId(x))
            .IsRequired();
        builder.HasOne(x => x.ToolStatus)
            .WithMany(x => x.Tools)
            .HasForeignKey(x => x.ToolStatusId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.Price)
            .HasColumnType("numeric(18,2)")
            .HasDefaultValue(0m)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasConversion(new DateTimeUtcConverter())
            .HasDefaultValueSql("timezone('utc', now())")
            .IsRequired();
    }
}
