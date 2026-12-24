using Application.Common.Interfaces;
using Domain.Models;
using Domain.Models.Companies;
using Domain.Models.DetectedTools;
using Domain.Models.Files;
using Domain.Models.Locations;
using Domain.Models.PhotoSessions;
using Domain.Models.Roles;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolLiabilities;
using Domain.Models.Tools;
using Domain.Models.ToolTransfers;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using Domain.Models.ToolPhotos;
using Domain.Models.ToolInfo;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Infrastructure.Security;
using System.Data;
using System.Linq.Expressions;
using System.Reflection;

namespace Infrastructure.Persistence;

public partial class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options,
    ICurrentTenant currentTenant,
    PersonalDataProtector protector)
    : DbContext(options), IApplicationDbContext
{
    /// <summary>Тіньова колонка users.email_lookup: за нею шукають email.</summary>
    internal const string EmailLookup = nameof(EmailLookup);

    /// <summary>Тіньова колонка users.phone_lookup, так само для телефону.</summary>
    internal const string PhoneLookup = nameof(PhoneLookup);

    /// <summary>Тіньова колонка user_devices.fcm_lookup: хеш ідентифікатора пристрою.</summary>
    internal const string FcmLookup = nameof(FcmLookup);

    internal PersonalDataProtector Protector => protector;

    /// <summary>
    /// Користувач за email у будь-якій компанії. Порівнювати саму колонку не
    /// можна: вона зашифрована.
    /// </summary>
    public IQueryable<User> UsersByEmail(string email)
    {
        var lookup = protector.Lookup(email);
        return Users.IgnoreQueryFilters().Where(u => EF.Property<string>(u, EmailLookup) == lookup);
    }

    /// <summary>Користувач за телефоном (у вигляді +380…) у будь-якій компанії.</summary>
    public IQueryable<User> UsersByPhone(string phone)
    {
        var lookup = protector.Lookup(phone);
        return Users.IgnoreQueryFilters().Where(u => EF.Property<string>(u, PhoneLookup) == lookup);
    }

    private void IndexEmails()
    {
        foreach (var entry in ChangeTracker.Entries<User>()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            entry.Property(EmailLookup).CurrentValue = Indexed(entry.Entity.Email);
            entry.Property(PhoneLookup).CurrentValue = Indexed(entry.Entity.Phone);
        }

        foreach (var entry in ChangeTracker.Entries<UserDevice>()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified))
            entry.Property(FcmLookup).CurrentValue = protector.Lookup(entry.Entity.FcmToken);

        string? Indexed(string? value) => value is null ? null : protector.Lookup(value);
    }

    /// <summary>Пристрій за ідентифікатором Firebase (порівнювати саму колонку не можна).</summary>
    public IQueryable<UserDevice> DevicesByToken(string token)
    {
        var lookup = protector.Lookup(token);
        return UserDevices.Where(d => EF.Property<string>(d, FcmLookup) == lookup);
    }

    // Referenced by the generated tenant query filters. EF rebinds member access
    // on the context instance to the live context at query compilation, so every
    // context instance filters by its own request's tenant.
    public Guid CurrentCompanyId => currentTenant.CompanyId;
    public bool TenantIsolationDisabled => currentTenant.IsolationDisabled;

    public DbSet<Company> Companies { get; set; }
    public DbSet<Domain.Models.EditPolicy.CompanyEditPolicy> CompanyEditPolicies { get; set; }
    public DbSet<Domain.Models.EditPolicy.WorkReportEdit> WorkReportEdits { get; set; }
    public DbSet<Domain.Models.Damage.DamageReport> DamageReports { get; set; }
    public DbSet<Domain.Models.Damage.PhotoComparison> PhotoComparisons { get; set; }
    public DbSet<Domain.Models.PhotoChecks.PhotoCheck> PhotoChecks { get; set; }
    public DbSet<Domain.Models.Damage.DamageAcknowledgement> DamageAcknowledgements { get; set; }
    public DbSet<Domain.Models.Damage.Contour> Contours { get; set; }
    public DbSet<Domain.Models.Damage.ContourChoice> ContourChoices { get; set; }
    public DbSet<Domain.Models.Damage.VehiclePhotoRule> VehiclePhotoRules { get; set; }
    public DbSet<Domain.Models.Developer.DeveloperGrant> DeveloperGrants { get; set; }
    public DbSet<Domain.Models.Developer.DeveloperAudit> DeveloperAudit { get; set; }
    public DbSet<Domain.Models.Developer.DeveloperRequest> DeveloperRequests { get; set; }
    public DbSet<Domain.Models.Localization.Language> Languages { get; set; }
    public DbSet<Domain.Models.Localization.Translation> Translations { get; set; }
    public DbSet<StoredFile> Files { get; set; }
    public DbSet<Role> Roles { get; set; }
    public DbSet<Location> Locations { get; set; }
    public DbSet<LocationType> LocationTypes { get; set; }
    public DbSet<User> Users { get; set; }
    public DbSet<UserSession> UserSessions { get; set; }
    public DbSet<UserDevice> UserDevices { get; set; }
    public DbSet<EmailChangeRequest> EmailChangeRequests { get; set; }
    public DbSet<Domain.Models.Imports.ImportBatch> ImportBatches { get; set; }
    public DbSet<Tool> Tools { get; set; }
    public DbSet<ToolStatus> ToolStatuses { get; set; }
    public DbSet<ToolAssignment> ToolAssignments { get; set; }
    public DbSet<ToolPhoto> ToolPhotos { get; set; }
    public DbSet<PhotoType> PhotoTypes { get; set; }
    public DbSet<ActionType> ActionTypes { get; set; }
    public DbSet<Brand> Brands { get; set; }
    public DbSet<Model> Models { get; set; }
    public DbSet<ToolType> ToolTypes { get; set; }
    public DbSet<ToolSubtype> ToolSubtypes { get; set; }
    public DbSet<PhotoSession> PhotoSessions { get; set; }
    public DbSet<PhotoForDetection> PhotosForDetection { get; set; }
    public DbSet<Domain.Models.Evidence.ActionEvidence> ActionEvidence { get; set; }
    public DbSet<Domain.Models.Evidence.AttentionFlag> AttentionFlags { get; set; }
    public DbSet<DetectedTool> DetectedTools { get; set; }
    public DbSet<ToolTransfer> ToolTransfers { get; set; }
    public DbSet<ToolLiability> ToolLiabilities { get; set; }
    public DbSet<ToolLiabilityClaim> ToolLiabilityClaims { get; set; }

    // --- Модуль техніки (автотранспорт і спецтехніка) ---
    public DbSet<VehicleBrand> VehicleBrands { get; set; }
    public DbSet<VehicleCategory> VehicleCategories { get; set; }
    public DbSet<VehicleStatus> VehicleStatuses { get; set; }
    public DbSet<VehicleModel> VehicleModels { get; set; }
    public DbSet<Vehicle> Vehicles { get; set; }
    public DbSet<VehiclePhoto> VehiclePhotos { get; set; }
    public DbSet<VehicleAssignment> VehicleAssignments { get; set; }
    public DbSet<VehicleTransfer> VehicleTransfers { get; set; }
    public DbSet<VehicleCoupling> VehicleCouplings { get; set; }
    public DbSet<VehicleMaintenance> VehicleMaintenance { get; set; }
    public DbSet<VehicleDocumentType> VehicleDocumentTypes { get; set; }
    public DbSet<VehicleDocument> VehicleDocuments { get; set; }
    public DbSet<FuelLog> FuelLogs { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        // Персональні дані в базі лежать зашифрованими; код бачить звичайні рядки.
        var encrypted = new ValueConverter<string, string>(
            value => protector.Protect(value), stored => protector.Unprotect(stored));
        modelBuilder.Entity<User>().Property<string>(nameof(User.Email)).HasConversion(encrypted);
        modelBuilder.Entity<User>().Property<string>(nameof(User.Phone)).HasConversion(encrypted);
        modelBuilder.Entity<User>().Property<string>(nameof(User.FcmToken)).HasConversion(encrypted);
        modelBuilder.Entity<UserDevice>().Property<string>(nameof(UserDevice.FcmToken)).HasConversion(encrypted);
        modelBuilder.Entity<EmailChangeRequest>().Property<string>(nameof(EmailChangeRequest.NewEmail)).HasConversion(encrypted);
        modelBuilder.Entity<Domain.Models.Rentals.Renter>().Property<string>(nameof(Domain.Models.Rentals.Renter.Phone)).HasConversion(encrypted);
        modelBuilder.Entity<Domain.Models.Rentals.Renter>().Property<string>(nameof(Domain.Models.Rentals.Renter.DocumentNote)).HasConversion(encrypted);

        // Tenant isolation, applied generically to every ITenantOwned entity:
        // required company_id column + FK + index, and a global query filter
        // (deny-by-default: an empty tenant matches no rows).
        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(t => typeof(ITenantOwned).IsAssignableFrom(t.ClrType)))
        {
            var entity = modelBuilder.Entity(entityType.ClrType);

            entity.Property<Guid>(nameof(ITenantOwned.CompanyId)).IsRequired();
            entity.HasIndex(nameof(ITenantOwned.CompanyId));
            entity.HasOne(typeof(Company))
                .WithMany()
                .HasForeignKey(nameof(ITenantOwned.CompanyId))
                .OnDelete(DeleteBehavior.Restrict);

            var parameter = Expression.Parameter(entityType.ClrType, "e");
            var filter = Expression.Lambda(
                Expression.OrElse(
                    Expression.Property(Expression.Constant(this), nameof(TenantIsolationDisabled)),
                    Expression.Equal(
                        Expression.Property(parameter, nameof(ITenantOwned.CompanyId)),
                        Expression.Property(Expression.Constant(this), nameof(CurrentCompanyId)))),
                parameter);

            entity.HasQueryFilter(filter);
        }

        // Довідники з власними записами компаній: видно системні (company_id
        // порожній) і свої, чужих — ні.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(t => typeof(ICompanyDictionaryEntry).IsAssignableFrom(t.ClrType)))
        {
            var entity = modelBuilder.Entity(entityType.ClrType);

            entity.HasOne(typeof(Company))
                .WithMany()
                .HasForeignKey(nameof(ICompanyDictionaryEntry.CompanyId))
                .OnDelete(DeleteBehavior.Restrict);

            var parameter = Expression.Parameter(entityType.ClrType, "e");
            var companyId = Expression.Property(parameter, nameof(ICompanyDictionaryEntry.CompanyId));
            var filter = Expression.Lambda(
                Expression.OrElse(
                    Expression.Property(Expression.Constant(this), nameof(TenantIsolationDisabled)),
                    Expression.OrElse(
                        Expression.Equal(companyId, Expression.Constant(null, typeof(Guid?))),
                        Expression.Equal(
                            companyId,
                            Expression.Convert(
                                Expression.Property(Expression.Constant(this), nameof(CurrentCompanyId)),
                                typeof(Guid?))))),
                parameter);

            entity.HasQueryFilter(filter);
        }

        // Дочірні таблиці власного company_id НЕ мають (це був другий шлях до
        // companies - транзитивна залежність і цикл у графі FK). Компанія
        // виводиться через обовʼязковий FK на власника, тому й ізоляція
        // будується так само - через навігацію, а не через власну колонку.
        modelBuilder.Entity<ToolPhoto>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Tool!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<ToolAssignment>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Tool!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<ToolTransfer>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.ToolAssignment!.Tool!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<ToolLiability>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.ToolAssignment!.Tool!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<ToolLiabilityClaim>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || Set<ToolLiability>().Any(l => l.Id == e.ToolLiabilityId
                    && l.ToolAssignment!.Tool!.CompanyId == CurrentCompanyId));

        modelBuilder.Entity<DetectedTool>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.PhotoSession!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<PhotoForDetection>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.PhotoSession!.CompanyId == CurrentCompanyId);

        // Техніка: company_id лише на vehicles, решта виводить компанію через неї.
        modelBuilder.Entity<VehiclePhoto>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Vehicle!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<VehicleAssignment>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Vehicle!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<VehicleTransfer>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Assignment!.Vehicle!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<VehicleCoupling>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Tractor!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<VehicleMaintenance>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Vehicle!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<VehicleDocument>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Vehicle!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<FuelLog>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Vehicle!.CompanyId == CurrentCompanyId);

        // Робочий час: компанія — через працівника.
        modelBuilder.Entity<Domain.Models.WorkTime.WorkShift>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.User!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<Domain.Models.WorkTime.WorkBreak>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Shift!.User!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<Domain.Models.WorkTime.WorkShiftEdit>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Shift!.User!.CompanyId == CurrentCompanyId);

        // Фотозвіти: компанія — через автора звіту.
        modelBuilder.Entity<Domain.Models.WorkReports.WorkReport>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.User!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<Domain.Models.WorkReports.WorkReportPhoto>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Report!.User!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<Domain.Models.WorkReports.WorkReportTool>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Report!.User!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<Domain.Models.WorkReports.WorkReportComment>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Report!.User!.CompanyId == CurrentCompanyId);

        // Оренда: позиції й платежі — через саму оренду (у неї власний company_id).
        modelBuilder.Entity<Domain.Models.Rentals.RentalItem>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Rental!.CompanyId == CurrentCompanyId);

        modelBuilder.Entity<Domain.Models.Rentals.RentalPayment>()
            .HasQueryFilter(e => TenantIsolationDisabled
                || e.Rental!.CompanyId == CurrentCompanyId);

        // Довідники (brands, models, tool_types, tool_statuses, location_types,
        // а також довідники техніки) фільтра не мають узагалі: вони глобальні.

        base.OnModelCreating(modelBuilder);
    }

    // Stamps the current tenant on every new tenant-owned row so no create
    // handler can forget it (and none can choose a foreign company: no DTO
    // carries a company id). Rows created outside a tenant context (e.g.
    // registration) set CompanyId explicitly before saving.
    private void StampTenantOnAddedEntries()
    {
        foreach (var entry in ChangeTracker.Entries<ITenantOwned>())
        {
            if (entry.State == EntityState.Added && entry.Entity.CompanyId == Guid.Empty)
                entry.Entity.CompanyId = currentTenant.CompanyId;
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampTenantOnAddedEntries();
        IndexEmails();
        RecordSyncChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        StampTenantOnAddedEntries();
        IndexEmails();
        RecordSyncChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public async Task<IDbTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
    {
        // Команда всередині більшої операції (синхронізація) отримує точку
        // збереження: її відкіт не чіпає решту.
        if (Database.CurrentTransaction is { } outer)
        {
            var name = $"sp_{Guid.NewGuid():N}";
            await outer.CreateSavepointAsync(name, cancellationToken);
            return new Savepoint(outer, name);
        }

        var transaction = await Database.BeginTransactionAsync(cancellationToken);

        return new ContextTransaction(transaction);
    }

    /// <summary>
    /// Черга за назвою до кінця транзакції: «порахувати й додати» паралельні запити роблять по одному.
    /// Виняток із правила «лише EF»: advisory-блокування в LINQ немає; назва — параметр.
    /// </summary>
    public Task LockAsync(string name, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({name}, 0))", cancellationToken);

    public bool InTransaction => Database.CurrentTransaction is not null;

    public void ClearTracked() => ChangeTracker.Clear();

    private sealed class Savepoint(IDbContextTransaction outer, string name) : IDbTransaction
    {
        private bool _finished;

        public IDbConnection? Connection => outer.GetDbTransaction().Connection;
        public IsolationLevel IsolationLevel => outer.GetDbTransaction().IsolationLevel;
        public void Commit()
        {
            outer.ReleaseSavepoint(name);
            _finished = true;
        }

        public void Rollback()
        {
            outer.RollbackToSavepoint(name);
            _finished = true;
        }

        // Як і справжня транзакція: вихід без Commit відкидає зроблене всередині.
        public void Dispose()
        {
            if (!_finished) Rollback();
        }
    }

    // Commit і Rollback мають іти через транзакцію EF: якщо викликати їх на
    // транзакції бази напряму, контекст і далі вважає її відкритою, і наступна
    // команда в тому самому запиті падає («Transaction is already completed»).
    private sealed class ContextTransaction(IDbContextTransaction transaction) : IDbTransaction
    {
        public IDbConnection? Connection => transaction.GetDbTransaction().Connection;
        public IsolationLevel IsolationLevel => transaction.GetDbTransaction().IsolationLevel;
        public void Commit() => transaction.Commit();
        public void Rollback() => transaction.Rollback();
        public void Dispose() => transaction.Dispose();
    }
}
