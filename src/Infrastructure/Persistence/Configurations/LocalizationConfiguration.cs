using Domain.Models.Localization;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class LanguageConfiguration : IEntityTypeConfiguration<Language>
{
    public void Configure(EntityTypeBuilder<Language> builder)
    {
        builder.ToTable("languages");
        builder.HasKey(x => x.Code);
        builder.Property(x => x.Code).HasColumnType("varchar(5)");
        builder.Property(x => x.Name).HasMaxLength(50).IsRequired();
        builder.HasData(
            new Language { Code = LanguageCodes.Ukrainian, Name = "Українська" },
            new Language { Code = LanguageCodes.English, Name = "English" });
    }
}

public class TranslationConfiguration : IEntityTypeConfiguration<Translation>
{
    public void Configure(EntityTypeBuilder<Translation> builder)
    {
        builder.ToTable("translations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.LanguageCode).HasColumnType("varchar(5)").IsRequired();
        builder.HasOne<Language>().WithMany().HasForeignKey(x => x.LanguageCode).OnDelete(DeleteBehavior.Cascade);
        builder.Property(x => x.Key).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Value).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.UpdatedAt).HasConversion(new DateTimeUtcConverter());
        builder.HasIndex(x => new { x.LanguageCode, x.Key }).IsUnique();
    }
}
