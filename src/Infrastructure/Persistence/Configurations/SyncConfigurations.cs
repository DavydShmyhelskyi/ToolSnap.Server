using Domain.Models.Files;
using Domain.Models.Sync;
using Domain.Models.Users;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class SyncChangeConfiguration : IEntityTypeConfiguration<SyncChange>
{
    public void Configure(EntityTypeBuilder<SyncChange> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Section)
            .HasColumnType("varchar(32)")
            .IsRequired();

        builder.Property(x => x.TransactionId)
            .HasDefaultValueSql("(pg_current_xact_id()::text)::bigint")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.ChangedAt)
            .HasDefaultValueSql("now()")
            .ValueGeneratedOnAdd()
            .HasConversion(new DateTimeUtcConverter());

        builder.HasIndex(x => new { x.CompanyId, x.TransactionId });
        builder.HasIndex(x => x.TransactionId);
    }
}

public class SyncHorizonConfiguration : IEntityTypeConfiguration<SyncHorizon>
{
    public void Configure(EntityTypeBuilder<SyncHorizon> builder)
    {
        builder.ToTable("sync_horizon");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.HasData(new { Id = 1, PurgedThrough = 0L });
    }
}

public class SyncActionConfiguration : IEntityTypeConfiguration<SyncAction>
{
    public void Configure(EntityTypeBuilder<SyncAction> builder)
    {
        builder.HasKey(x => x.Id);
        // Ключ дає телефон, а не сервер.
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.UserId)
            .HasConversion(x => x.Value, x => new UserId(x));

        builder.Property(x => x.Type).HasColumnType("varchar(40)").IsRequired();
        builder.Property(x => x.Status).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.Error).HasColumnType("varchar(500)");
        builder.Property(x => x.Summary).HasColumnType("varchar(500)");

        builder.Property(x => x.OccurredAt).HasConversion(new DateTimeUtcConverter());
        builder.Property(x => x.ReceivedAt).HasConversion(new DateTimeUtcConverter());

        builder.Property(x => x.FileId)
            .HasConversion(x => x!.Value, x => new StoredFileId(x));

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.File)
            .WithMany()
            .HasForeignKey(x => x.FileId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
