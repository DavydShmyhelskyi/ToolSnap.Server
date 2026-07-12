using Application.Common.Interfaces;
using Domain.Models;
using Domain.Models.Companies;
using Domain.Models.DetectedTools;
using Domain.Models.Locations;
using Domain.Models.PhotoSessions;
using Domain.Models.Roles;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolLiabilities;
using Domain.Models.Tools;
using Domain.Models.ToolTransfers;
using Domain.Models.Users;
using Domain.Models.ToolPhotos;
using Domain.Models.ToolInfo;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;
using System.Linq.Expressions;
using System.Reflection;

namespace Infrastructure.Persistence;

public class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options,
    ICurrentTenant currentTenant)
    : DbContext(options), IApplicationDbContext
{
    // Referenced by the generated tenant query filters. EF rebinds member access
    // on the context instance to the live context at query compilation, so every
    // context instance filters by its own request's tenant.
    public Guid CurrentCompanyId => currentTenant.CompanyId;
    public bool TenantIsolationDisabled => currentTenant.IsolationDisabled;

    public DbSet<Company> Companies { get; set; }
    public DbSet<Role> Roles { get; set; }
    public DbSet<Location> Locations { get; set; }
    public DbSet<LocationType> LocationTypes { get; set; }
    public DbSet<User> Users { get; set; }
    public DbSet<Tool> Tools { get; set; }
    public DbSet<ToolStatus> ToolStatuses { get; set; }
    public DbSet<ToolAssignment> ToolAssignments { get; set; }
    public DbSet<ToolPhoto> ToolPhotos { get; set; }
    public DbSet<PhotoType> PhotoTypes { get; set; }
    public DbSet<ActionType> ActionTypes { get; set; }
    public DbSet<Brand> Brands { get; set; }
    public DbSet<Model> Models { get; set; }
    public DbSet<ToolType> ToolTypes { get; set; }
    public DbSet<PhotoSession> PhotoSessions { get; set; }
    public DbSet<PhotoForDetection> PhotosForDetection { get; set; }
    public DbSet<DetectedTool> DetectedTools { get; set; }
    public DbSet<ToolTransfer> ToolTransfers { get; set; }
    public DbSet<ToolLiability> ToolLiabilities { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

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
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        StampTenantOnAddedEntries();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public async Task<IDbTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
    {
        var transaction = await Database.BeginTransactionAsync(cancellationToken);

        return transaction.GetDbTransaction();
    }
}
