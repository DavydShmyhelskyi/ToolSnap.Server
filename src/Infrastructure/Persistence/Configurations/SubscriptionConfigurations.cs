using Domain.Models.Subscriptions;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class SubscriptionConfiguration : IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.ActiveUntil).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.UpdatedAt).HasConversion(new DateTimeUtcConverter());

        // Одна підписка на компанію.
        builder.HasIndex(x => x.CompanyId).IsUnique();
    }
}

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Period).HasConversion<string>().HasColumnType("varchar(10)");
        builder.Property(x => x.Amount).HasColumnType("numeric(12,2)");
        builder.Property(x => x.Currency).HasColumnType("varchar(3)").IsRequired();
        builder.Property(x => x.Provider).HasColumnType("varchar(30)").IsRequired();
        builder.Property(x => x.ExternalId).HasColumnType("varchar(100)");
        builder.Property(x => x.Status).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.CreatedAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.PaidFrom).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.PaidUntil).HasConversion(new DateTimeUtcConverter());
    }
}
