using Application.Common.Interfaces.Queries;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class VehicleOperationQueries(ApplicationDbContext context) : IVehicleOperationQueries
    {
        private static Option<T> ToOption<T>(T? entity) where T : class
            => entity is null ? Option<T>.None : Option<T>.Some(entity);

        private IQueryable<VehicleAssignment> Assignments =>
            context.VehicleAssignments.Include(a => a.Vehicle);

        private IQueryable<VehicleTransfer> Transfers =>
            context.VehicleTransfers.Include(t => t.Assignment);

        private IQueryable<VehicleCoupling> Couplings =>
            context.VehicleCouplings.Include(c => c.Tractor).Include(c => c.Trailer);

        private IQueryable<VehicleDocument> Documents =>
            context.VehicleDocuments.Include(d => d.DocumentType).Include(d => d.File);

        private IQueryable<FuelLog> FuelLogs =>
            context.FuelLogs.Include(f => f.Receipt);

        public async Task<IReadOnlyList<VehicleAssignment>> GetAssignmentsAsync(CancellationToken cancellationToken)
            => await Assignments.AsNoTracking().OrderByDescending(a => a.TakenAt).ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<VehicleAssignment>> GetAssignmentsPageAsync(
            int skip, int take, CancellationToken cancellationToken)
            => await Assignments.AsNoTracking().OrderByDescending(a => a.TakenAt).ThenBy(a => a.Id)
                .Skip(skip).Take(take).ToListAsync(cancellationToken);

        public async Task<int> CountAssignmentsAsync(CancellationToken cancellationToken)
            => await Assignments.CountAsync(cancellationToken);

        public async Task<IReadOnlyList<VehicleTransfer>> GetTransfersPageAsync(
            int skip, int take, CancellationToken cancellationToken)
            => await Transfers.AsNoTracking().OrderByDescending(t => t.InitiatedAt).ThenBy(t => t.Id)
                .Skip(skip).Take(take).ToListAsync(cancellationToken);

        public async Task<int> CountTransfersAsync(CancellationToken cancellationToken)
            => await Transfers.CountAsync(cancellationToken);

        public async Task<IReadOnlyList<FuelLog>> GetFuelLogsPageAsync(
            int skip, int take, CancellationToken cancellationToken)
            => await FuelLogs.AsNoTracking().OrderByDescending(f => f.FueledAt).ThenBy(f => f.Id)
                .Skip(skip).Take(take).ToListAsync(cancellationToken);

        public async Task<int> CountFuelLogsAsync(CancellationToken cancellationToken)
            => await FuelLogs.CountAsync(cancellationToken);

        public async Task<Option<VehicleAssignment>> GetAssignmentByIdAsync(VehicleAssignmentId id, CancellationToken cancellationToken)
            => ToOption(await Assignments.FirstOrDefaultAsync(a => a.Id == id, cancellationToken));

        public Task<DateTime?> LastReturnedAtAsync(VehicleId vehicleId, CancellationToken cancellationToken) =>
            context.VehicleAssignments
                .Where(a => a.VehicleId == vehicleId)
                .MaxAsync(a => a.ReturnedAt, cancellationToken);

        public async Task<Option<VehicleAssignment>> GetActiveAssignmentAsync(VehicleId vehicleId, CancellationToken cancellationToken)
            => ToOption(await Assignments.FirstOrDefaultAsync(
                a => a.VehicleId == vehicleId && a.ReturnedAt == null, cancellationToken));

        public async Task<IReadOnlyList<VehicleAssignment>> GetAssignmentsByUserAsync(UserId userId, CancellationToken cancellationToken)
            => await Assignments
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.TakenAt)
                .ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<VehicleTransfer>> GetTransfersAsync(CancellationToken cancellationToken)
            => await Transfers.AsNoTracking().OrderByDescending(t => t.InitiatedAt).ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<VehicleTransfer>> GetTransfersForUserAsync(UserId userId, CancellationToken cancellationToken)
            => await Transfers
                .Where(t => t.FromUserId == userId || t.ToUserId == userId)
                .OrderByDescending(t => t.InitiatedAt)
                .ToListAsync(cancellationToken);

        public async Task<Option<VehicleTransfer>> GetTransferByIdAsync(VehicleTransferId id, CancellationToken cancellationToken)
            => ToOption(await Transfers.FirstOrDefaultAsync(t => t.Id == id, cancellationToken));

        public async Task<Option<VehicleTransfer>> GetPendingTransferAsync(VehicleAssignmentId assignmentId, CancellationToken cancellationToken)
            => ToOption(await Transfers.FirstOrDefaultAsync(
                t => t.VehicleAssignmentId == assignmentId && t.Status == VehicleTransferStatus.Pending,
                cancellationToken));

        public async Task<IReadOnlyList<VehicleCoupling>> GetCouplingsAsync(CancellationToken cancellationToken)
            => await Couplings.OrderByDescending(c => c.CoupledAt).ToListAsync(cancellationToken);

        public async Task<Option<VehicleCoupling>> GetCouplingByIdAsync(VehicleCouplingId id, CancellationToken cancellationToken)
            => ToOption(await Couplings.FirstOrDefaultAsync(c => c.Id == id, cancellationToken));

        public async Task<Option<VehicleCoupling>> GetActiveCouplingAsync(VehicleId vehicleId, CancellationToken cancellationToken)
            => ToOption(await Couplings.FirstOrDefaultAsync(
                c => c.UncoupledAt == null
                     && (c.TractorVehicleId == vehicleId || c.TrailerVehicleId == vehicleId),
                cancellationToken));

        public async Task<IReadOnlyList<VehicleMaintenance>> GetMaintenanceAsync(CancellationToken cancellationToken)
            => await context.VehicleMaintenance
                .OrderByDescending(m => m.PerformedAt)
                .ToListAsync(cancellationToken);

        public async Task<Option<VehicleMaintenance>> GetMaintenanceByIdAsync(VehicleMaintenanceId id, CancellationToken cancellationToken)
            => ToOption(await context.VehicleMaintenance.FirstOrDefaultAsync(m => m.Id == id, cancellationToken));

        public async Task<int?> GetCurrentUsageAsync(VehicleId vehicleId, CancellationToken cancellationToken)
        {
            // Пробіг/мотогодини не зберігаються на техніці: беремо максимум із
            // подій ТО та підтверджених заправок.
            var fromMaintenance = await context.VehicleMaintenance
                .Where(m => m.VehicleId == vehicleId && m.UsageAtEvent != null)
                .MaxAsync(m => (int?)m.UsageAtEvent, cancellationToken);

            var fromFuel = await context.FuelLogs
                .Where(f => f.VehicleId == vehicleId
                            && f.UsageAtEvent != null
                            && f.Status == FuelLogStatus.Approved)
                .MaxAsync(f => (int?)f.UsageAtEvent, cancellationToken);

            if (fromMaintenance is null) return fromFuel;
            if (fromFuel is null) return fromMaintenance;

            return Math.Max(fromMaintenance.Value, fromFuel.Value);
        }

        public async Task<IReadOnlyList<VehicleDocument>> GetDocumentsAsync(CancellationToken cancellationToken)
            => await Documents.OrderBy(d => d.ValidTo).ToListAsync(cancellationToken);

        public async Task<Option<VehicleDocument>> GetDocumentByIdAsync(VehicleDocumentId id, CancellationToken cancellationToken)
            => ToOption(await Documents.FirstOrDefaultAsync(d => d.Id == id, cancellationToken));

        public async Task<IReadOnlyList<VehicleDocument>> GetExpiringDocumentsAsync(DateTime threshold, CancellationToken cancellationToken)
            => await Documents
                .Where(d => d.ValidTo != null && d.ValidTo <= threshold)
                .OrderBy(d => d.ValidTo)
                .ToListAsync(cancellationToken);

        public async Task<int> CountOverdueAssignmentsAsync(CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            return await context.VehicleAssignments.CountAsync(
                a => a.ReturnedAt == null && a.DueAt < now, cancellationToken);
        }

        public Task<int> CountOpenAssignmentsAsync(CancellationToken cancellationToken)
            => context.VehicleAssignments.CountAsync(a => a.ReturnedAt == null, cancellationToken);

        public Task<int> CountPendingFuelLogsAsync(CancellationToken cancellationToken)
            => context.FuelLogs.CountAsync(f => f.Status == FuelLogStatus.Pending, cancellationToken);

        public async Task<IReadOnlyList<(DateTime At, decimal Amount)>> GetFuelCostsAsync(
            DateTime from, CancellationToken cancellationToken)
            => (await context.FuelLogs
                    .Where(f => f.Status == FuelLogStatus.Approved && f.FueledAt >= from)
                    .Select(f => new { f.FueledAt, f.Amount }).ToListAsync(cancellationToken))
                .Select(f => (f.FueledAt, f.Amount)).ToList();

        public async Task<IReadOnlyList<FuelLog>> GetFuelLogsAsync(CancellationToken cancellationToken)
            => await FuelLogs.AsNoTracking().OrderByDescending(f => f.FueledAt).ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<FuelLog>> GetFuelLogsByUserAsync(UserId userId, CancellationToken cancellationToken)
            => await FuelLogs
                .Where(f => f.UserId == userId)
                .OrderByDescending(f => f.FueledAt)
                .ToListAsync(cancellationToken);

        public async Task<Option<FuelLog>> GetFuelLogByIdAsync(FuelLogId id, CancellationToken cancellationToken)
            => ToOption(await FuelLogs.FirstOrDefaultAsync(f => f.Id == id, cancellationToken));

        public async Task<IReadOnlyList<FuelLog>> GetPendingFuelLogsAsync(CancellationToken cancellationToken)
            => await FuelLogs
                .Where(f => f.Status == FuelLogStatus.Pending)
                .OrderBy(f => f.FueledAt)
                .ToListAsync(cancellationToken);
    }
}
