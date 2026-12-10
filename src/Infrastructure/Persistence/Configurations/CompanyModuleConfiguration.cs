using Domain.Models.Modules;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class CompanyModuleConfiguration : IEntityTypeConfiguration<CompanyModule>
{
    public void Configure(EntityTypeBuilder<CompanyModule> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Module).HasColumnType("varchar(30)").IsRequired();
        builder.Property(x => x.EnabledAt).HasConversion(new DateTimeUtcConverter());

        // Модуль у компанії вмикається один раз.
        builder.HasIndex(x => new { x.CompanyId, x.Module }).IsUnique();
    }
}
