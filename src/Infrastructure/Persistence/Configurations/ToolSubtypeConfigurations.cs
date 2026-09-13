using Domain.Models.ToolInfo;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class ToolSubtypeConfiguration : IEntityTypeConfiguration<ToolSubtype>
{
    public void Configure(EntityTypeBuilder<ToolSubtype> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(x => x.Value, x => new ToolSubtypeId(x));

        builder.Property(x => x.Title)
            .HasColumnType("varchar(255)")
            .IsRequired();

        // Назва — бізнес-ключ довідника.
        builder.HasIndex(t => t.Title).IsUnique();
    }
}
