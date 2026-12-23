using Application.Common.Interfaces.Queries;
using Domain.Models.Locations;
using Domain.Models.Sync;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolInfo;
using Domain.Models.ToolLiabilities;
using Domain.Models.Tools;
using Domain.Models.ToolTransfers;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class SyncQueries(ApplicationDbContext context) : ISyncQueries
    {
        public Task<long> CurrentCursorAsync(CancellationToken cancellationToken) =>
            context.CurrentSyncCursorAsync(cancellationToken);

        public async Task<long> PurgedThroughAsync(CancellationToken cancellationToken) =>
            await context.SyncHorizons.AsNoTracking().Select(h => h.PurgedThrough).FirstOrDefaultAsync(cancellationToken);

        public async Task<IReadOnlyList<ChangedEntity>> ChangesSinceAsync(
            long cursor, Guid companyId, CancellationToken cancellationToken)
            => await context.SyncChanges
                .Where(c => (c.CompanyId == companyId || c.CompanyId == null) && c.TransactionId >= cursor)
                .Select(c => new ChangedEntity(c.Section, c.EntityId))
                .Distinct()
                .ToListAsync(cancellationToken);

        public Task<IReadOnlyList<ToolType>> ToolTypesAsync(IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var query = context.ToolTypes.AsNoTracking();
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new ToolTypeId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<Brand>> BrandsAsync(IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var query = context.Brands.AsNoTracking();
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new BrandId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<Model>> ModelsAsync(IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var query = context.Models.AsNoTracking();
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new ModelId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<VehicleBrand>> VehicleBrandsAsync(IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var query = context.VehicleBrands.AsNoTracking();
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new VehicleBrandId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<VehicleCategory>> VehicleCategoriesAsync(
            IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var query = context.VehicleCategories.AsNoTracking();
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new VehicleCategoryId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<VehicleModel>> VehicleModelsAsync(IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var query = context.VehicleModels.AsNoTracking();
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new VehicleModelId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<Location>> LocationsAsync(IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var query = context.Locations.AsNoTracking();
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new LocationId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<User>> UsersAsync(IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var query = context.Users.AsNoTracking();
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new UserId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<Tool>> ToolsAsync(IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var query = context.Tools.AsNoTracking().Include(t => t.Model).Include(t => t.ToolStatus).AsQueryable();
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new ToolId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<ToolAssignment>> LatestAssignmentsAsync(
            IReadOnlyList<Guid>? toolIds, CancellationToken ct)
        {
            // Відкрита видача завжди остання: годинник телефона міг записати їй час, раніший за закриту.
            var query = context.ToolAssignments.AsNoTracking()
                .Where(a => a.ReturnedAt == null
                    || !context.ToolAssignments.Any(b => b.ToolId == a.ToolId
                        && (b.TakenAt > a.TakenAt || b.ReturnedAt == null)));
            if (toolIds is null) return ListAsync(query, ct);
            var keys = toolIds.Select(i => new ToolId(i)).ToList();
            return ListAsync(query.Where(a => keys.Contains(a.ToolId)), ct);
        }

        public Task<IReadOnlyList<ToolAssignment>> AssignmentsAsync(
            UserId userId, IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var query = context.ToolAssignments.AsNoTracking().Where(a => a.UserId == userId);
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new ToolAssignmentId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<ToolTransfer>> TransfersAsync(
            UserId userId, IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var query = context.ToolTransfers.AsNoTracking()
                .Include(t => t.ToolAssignment)
                .Where(t => t.FromUserId == userId || t.ToUserId == userId);
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new ToolTransferId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<ToolLiability>> LiabilitiesAsync(
            UserId userId, IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            // Те саме, що показує GET tool-valuations/worker/{id}/liabilities.
            var query = context.ToolLiabilities.AsNoTracking()
                .Include(x => x.ToolAssignment)
                .Include(x => x.Claims).ThenInclude(c => c.Receipt)
                .Where(x => x.UserId == userId
                    && (x.Status == ToolLiabilityStatus.Damaged
                        || x.Status == ToolLiabilityStatus.Lost
                        || x.Status == ToolLiabilityStatus.Compensated
                        || x.Status == ToolLiabilityStatus.WrittenOff));
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new ToolLiabilityId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<Vehicle>> VehiclesAsync(IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var query = context.Vehicles.AsNoTracking().Include(v => v.Model).AsQueryable();
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new VehicleId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<VehicleAssignment>> ActiveVehicleAssignmentsAsync(
            IReadOnlyList<Guid>? vehicleIds, CancellationToken ct)
        {
            var query = context.VehicleAssignments.AsNoTracking().Where(a => a.ReturnedAt == null);
            if (vehicleIds is null) return ListAsync(query, ct);
            var keys = vehicleIds.Select(i => new VehicleId(i)).ToList();
            return ListAsync(query.Where(a => keys.Contains(a.VehicleId)), ct);
        }

        public Task<IReadOnlyList<VehiclePhoto>> VehiclePhotosAsync(
            IReadOnlyList<Guid>? vehicleIds, CancellationToken ct)
        {
            var query = context.VehiclePhotos.AsNoTracking();
            if (vehicleIds is null) return ListAsync(query, ct);
            var keys = vehicleIds.Select(i => new VehicleId(i)).ToList();
            return ListAsync(query.Where(p => keys.Contains(p.VehicleId)), ct);
        }

        public Task<IReadOnlyList<VehicleAssignment>> VehicleAssignmentsAsync(
            UserId userId, IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var query = context.VehicleAssignments.AsNoTracking().Where(a => a.UserId == userId);
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new VehicleAssignmentId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<VehicleTransfer>> VehicleTransfersAsync(
            UserId userId, IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var query = context.VehicleTransfers.AsNoTracking()
                .Include(t => t.Assignment)
                .Where(t => t.FromUserId == userId || t.ToUserId == userId);
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new VehicleTransferId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<FuelLog>> FuelLogsAsync(
            UserId userId, IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var query = context.FuelLogs.AsNoTracking().Where(l => l.UserId == userId);
            if (ids is null) return ListAsync(query, ct);
            var keys = ids.Select(i => new FuelLogId(i)).ToList();
            return ListAsync(query.Where(x => keys.Contains(x.Id)), ct);
        }

        public Task<IReadOnlyList<SyncAction>> ProblemsAsync(CancellationToken ct) =>
            ListAsync(context.SyncActions.AsNoTracking()
                .Include(a => a.User)
                .Where(a => a.Status != SyncStatuses.Applied && a.ResolvedAt == null)
                .OrderByDescending(a => a.ReceivedAt), ct);

        public Task<SyncAction?> FindActionAsync(Guid id, CancellationToken ct) =>
            context.SyncActions.AsNoTracking()
                .Include(a => a.File)
                .FirstOrDefaultAsync(a => a.Id == id, ct);

        private static async Task<IReadOnlyList<T>> ListAsync<T>(IQueryable<T> query, CancellationToken ct)
            => await query.ToListAsync(ct);
    }
}
