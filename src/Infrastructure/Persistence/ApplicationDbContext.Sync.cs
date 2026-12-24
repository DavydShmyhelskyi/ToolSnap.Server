using Domain.Models.Locations;
using Domain.Models.Sync;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolInfo;
using Domain.Models.ToolLiabilities;
using Domain.Models.Tools;
using Domain.Models.ToolTransfers;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Infrastructure.Persistence;

// Журнал змін для синхронізації телефонів: пишеться тим самим SaveChanges, що й
// сама зміна, тому розійтися вони не можуть.
public partial class ApplicationDbContext
{
    public DbSet<SyncChange> SyncChanges { get; set; }
    public DbSet<SyncHorizon> SyncHorizons { get; set; }
    public DbSet<SyncAction> SyncActions { get; set; }
    public DbSet<Domain.Models.Notifications.NotificationOutboxItem> NotificationOutbox { get; set; }
    public DbSet<Domain.Models.Subscriptions.Subscription> Subscriptions { get; set; }
    public DbSet<Domain.Models.Users.AdminLoginRequest> AdminLoginRequests { get; set; }
    public DbSet<Domain.Models.Subscriptions.Payment> Payments { get; set; }
    public DbSet<Domain.Models.Modules.CompanyModule> CompanyModules { get; set; }
    public DbSet<Domain.Models.WorkTime.WorkShift> WorkShifts { get; set; }
    public DbSet<Domain.Models.WorkTime.WorkBreak> WorkBreaks { get; set; }
    public DbSet<Domain.Models.WorkTime.WorkShiftEdit> WorkShiftEdits { get; set; }
    public DbSet<Domain.Models.WorkReports.WorkReport> WorkReports { get; set; }
    public DbSet<Domain.Models.WorkReports.WorkReportPhoto> WorkReportPhotos { get; set; }
    public DbSet<Domain.Models.WorkReports.WorkReportTool> WorkReportTools { get; set; }
    public DbSet<Domain.Models.WorkReports.WorkReportComment> WorkReportComments { get; set; }
    public DbSet<Domain.Models.Rentals.Renter> Renters { get; set; }
    public DbSet<Domain.Models.Rentals.Rental> Rentals { get; set; }
    public DbSet<Domain.Models.Rentals.RentalItem> RentalItems { get; set; }
    public DbSet<Domain.Models.Rentals.RentalPayment> RentalPayments { get; set; }
    public DbSet<Domain.Models.Detection.DetectionJob> DetectionJobs { get; set; }
    public DbSet<Domain.Models.Detection.AiCall> AiCalls { get; set; }
    public DbSet<Domain.Models.Detection.CompanyDetectionLimit> CompanyDetectionLimits { get; set; }
    public DbSet<Domain.Models.Detection.SystemSetting> SystemSettings { get; set; }

    private void RecordSyncChanges()
    {
        var entries = ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        var changes = new HashSet<(Guid? Company, string Section, Guid Id)>();
        foreach (var entry in entries)
            foreach (var (section, id) in Affected(entry.Entity))
            {
                var company = CompanyOf(entry);
                // Порожня компанія — запис поза запитом компанії: нікому його не показуємо.
                if (company != Guid.Empty)
                    changes.Add((company, section, id));
            }

        foreach (var (company, section, id) in changes)
            SyncChanges.Add(SyncChange.New(company, section, id));
    }

    private Guid? CompanyOf(EntityEntry entry) => entry.Entity switch
    {
        ITenantOwned owned => owned.CompanyId,
        ICompanyDictionaryEntry dictionary => dictionary.CompanyId,
        _ => currentTenant.CompanyId
    };

    private static IEnumerable<(string Section, Guid Id)> Affected(object entity)
    {
        switch (entity)
        {
            case Tool tool:
                yield return (SyncSectionNames.Tools, tool.Id.Value);
                break;
            case ToolAssignment assignment:
                yield return (SyncSectionNames.Assignments, assignment.Id.Value);
                // Хто тримає інструмент — частина картки інструмента на телефоні.
                yield return (SyncSectionNames.Tools, assignment.ToolId.Value);
                break;
            case ToolTransfer transfer:
                yield return (SyncSectionNames.Transfers, transfer.Id.Value);
                break;
            case ToolLiability liability:
                yield return (SyncSectionNames.Liabilities, liability.Id.Value);
                break;
            case ToolLiabilityClaim claim:
                yield return (SyncSectionNames.Liabilities, claim.ToolLiabilityId.Value);
                break;
            case Vehicle vehicle:
                yield return (SyncSectionNames.Vehicles, vehicle.Id.Value);
                break;
            case VehiclePhoto photo:
                yield return (SyncSectionNames.Vehicles, photo.VehicleId.Value);
                break;
            case VehicleAssignment assignment:
                yield return (SyncSectionNames.VehicleAssignments, assignment.Id.Value);
                yield return (SyncSectionNames.Vehicles, assignment.VehicleId.Value);
                break;
            case VehicleTransfer transfer:
                yield return (SyncSectionNames.VehicleTransfers, transfer.Id.Value);
                break;
            case FuelLog log:
                yield return (SyncSectionNames.FuelLogs, log.Id.Value);
                break;
            case Location location:
                yield return (SyncSectionNames.Locations, location.Id.Value);
                break;
            case Domain.Models.WorkTime.WorkShift shift:
                yield return (SyncSectionNames.WorkShifts, shift.Id);
                break;
            case Domain.Models.WorkTime.WorkBreak pause:
                yield return (SyncSectionNames.WorkShifts, pause.ShiftId);
                break;
            case Domain.Models.WorkReports.WorkReport report:
                yield return (SyncSectionNames.WorkReports, report.Id);
                break;
            case Domain.Models.WorkReports.WorkReportComment comment:
                yield return (SyncSectionNames.WorkReports, comment.ReportId);
                break;
            case Domain.Models.Rentals.Rental rental:
                yield return (SyncSectionNames.Rentals, rental.Id);
                break;
            case Domain.Models.Rentals.RentalItem item:
                yield return (SyncSectionNames.Rentals, item.RentalId);
                // Чи вільний інструмент — частина його картки на телефоні.
                yield return (SyncSectionNames.Tools, item.ToolId.Value);
                break;
            case User user:
                yield return (SyncSectionNames.Users, user.Id.Value);
                break;
            case ToolType type:
                yield return (SyncSectionNames.ToolTypes, type.Id.Value);
                break;
            case Brand brand:
                yield return (SyncSectionNames.Brands, brand.Id.Value);
                break;
            case Model model:
                yield return (SyncSectionNames.Models, model.Id.Value);
                break;
            case VehicleBrand brand:
                yield return (SyncSectionNames.VehicleBrands, brand.Id.Value);
                break;
            case VehicleCategory category:
                yield return (SyncSectionNames.VehicleCategories, category.Id.Value);
                break;
            case VehicleModel model:
                yield return (SyncSectionNames.VehicleModels, model.Id.Value);
                break;
        }
    }

    /// <summary>Позначка «все, що завершилося до цієї транзакції, вже видно».</summary>
    internal async Task<long> CurrentSyncCursorAsync(CancellationToken cancellationToken) =>
        await Database
            .SqlQueryRaw<long>("select pg_snapshot_xmin(pg_current_snapshot())::text::bigint as \"Value\"")
            .SingleAsync(cancellationToken);
}
