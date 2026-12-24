using Api.DTOs;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Services;
using Domain.Models;
using Domain.Models.Modules;
using Domain.Models.Sync;
using Domain.Models.Users;

namespace Api.Services
{
    /// <summary>Складає те, що телефон має змінити у своїй базі.</summary>
    public class SyncSnapshotBuilder(
        ISyncQueries queries, IWorkShiftQueries workShifts, IWorkReportQueries workReports,
        IRentalQueries rentals, IModuleAccess modules, ICurrentTenant tenant)
    {
        /// <param name="userId">Чий це телефон.</param>
        /// <param name="seesPlaces">
        /// Адміністрація: бачить, де колеги, і повні дані оренди; працівникові — ні того, ні того.
        /// </param>
        /// <param name="changes">Що змінилося; <c>null</c> — потрібен повний набір.</param>
        /// <param name="ct">Скасування.</param>
        public async Task<(SyncSectionsDto Changed, Dictionary<string, IReadOnlyList<Guid>> Deleted)> BuildAsync(
            UserId userId,
            bool seesPlaces,
            IReadOnlyList<ChangedEntity>? changes,
            CancellationToken ct)
        {
            var deleted = new Dictionary<string, IReadOnlyList<Guid>>();

            // null — повний набір; порожній список — розділ не чіпали.
            IReadOnlyList<Guid>? Ids(string section) =>
                changes?.Where(c => c.Section == section).Select(c => c.Id).ToList();

            async Task<IReadOnlyList<TDto>> Section<TDto>(
                string name,
                Func<IReadOnlyList<Guid>?, Task<IReadOnlyList<TDto>>> load,
                Func<TDto, Guid> idOf)
            {
                var ids = Ids(name);
                if (ids is { Count: 0 }) return [];

                var found = await load(ids);
                if (ids is not null)
                {
                    var gone = ids.Except(found.Select(idOf)).ToList();
                    if (gone.Count > 0) deleted[name] = gone;
                }

                return found;
            }

            static IReadOnlyList<TDto> Map<T, TDto>(IReadOnlyList<T> items, Func<T, TDto> map) =>
                items.Select(map).ToList();

            var sections = new SyncSectionsDto
            {
                ToolTypes = await Section(SyncSectionNames.ToolTypes,
                    async ids => Map(await queries.ToolTypesAsync(ids, ct), ToolTypeDto.FromDomain), x => x.Id),
                Brands = await Section(SyncSectionNames.Brands,
                    async ids => Map(await queries.BrandsAsync(ids, ct), BrandDto.FromDomain), x => x.Id),
                Models = await Section(SyncSectionNames.Models,
                    async ids => Map(await queries.ModelsAsync(ids, ct), ModelDto.FromDomain), x => x.Id),
                VehicleBrands = await Section(SyncSectionNames.VehicleBrands,
                    async ids => Map(await queries.VehicleBrandsAsync(ids, ct), VehicleBrandDto.FromDomain), x => x.Id),
                VehicleCategories = await Section(SyncSectionNames.VehicleCategories,
                    async ids => Map(await queries.VehicleCategoriesAsync(ids, ct), VehicleCategoryDto.FromDomain),
                    x => x.Id),
                VehicleModels = await Section(SyncSectionNames.VehicleModels,
                    async ids => Map(await queries.VehicleModelsAsync(ids, ct), VehicleModelDto.FromDomain), x => x.Id),
                Locations = await Section(SyncSectionNames.Locations,
                    async ids => Map(await queries.LocationsAsync(ids, ct), LocationDto.FromDomain), x => x.Id),
                Users = await Section(SyncSectionNames.Users,
                    async ids => Map(await queries.UsersAsync(ids, ct), u =>
                    {
                        var place = seesPlaces || u.Id == userId;
                        return new SyncUserDto(u.Id.Value, u.FullName, u.IsActive,
                            place ? u.Latitude : null, place ? u.Longitude : null);
                    }),
                    x => x.Id),
                Tools = await Section(SyncSectionNames.Tools, ids => ToolsAsync(ids, ct), x => x.Id),
                Assignments = await Section(SyncSectionNames.Assignments,
                    async ids => Map(await queries.AssignmentsAsync(userId, ids, ct), ToolAssignmentDto.FromDomain),
                    x => x.Id),
                Transfers = await Section(SyncSectionNames.Transfers,
                    async ids => Map(await queries.TransfersAsync(userId, ids, ct), ToolTransferDto.FromDomain),
                    x => x.Id),
                Liabilities = await Section(SyncSectionNames.Liabilities,
                    async ids => Map(await queries.LiabilitiesAsync(userId, ids, ct), ToolLiabilityDto.FromDomain),
                    x => x.Id),
                Vehicles = await Section(SyncSectionNames.Vehicles, ids => VehiclesAsync(ids, ct), x => x.Id),
                VehicleAssignments = await Section(SyncSectionNames.VehicleAssignments,
                    async ids => Map(await queries.VehicleAssignmentsAsync(userId, ids, ct),
                        VehicleAssignmentDto.FromDomain),
                    x => x.Id),
                VehicleTransfers = await Section(SyncSectionNames.VehicleTransfers,
                    async ids => Map(await queries.VehicleTransfersAsync(userId, ids, ct),
                        VehicleTransferDto.FromDomain),
                    x => x.Id),
                FuelLogs = await Section(SyncSectionNames.FuelLogs,
                    async ids => Map(await queries.FuelLogsAsync(userId, ids, ct), FuelLogDto.FromDomain), x => x.Id),
                WorkShifts = await Section(SyncSectionNames.WorkShifts,
                    async ids => Map(await workShifts.OwnAsync(userId, ids, ct), WorkShiftDto.FromDomain), x => x.Id),
                WorkReports = await Section(SyncSectionNames.WorkReports,
                    async ids => Map(await workReports.OwnAsync(userId, ids, ct), WorkReportDto.FromDomain), x => x.Id),
                Rentals = await Section(SyncSectionNames.Rentals,
                    // Вимкнений модуль для телефона порожній, як і його маршрути.
                    async ids => await modules.IsEnabledAsync(tenant.CompanyId, ModuleNames.ToolRental, ct)
                        ? Map(await rentals.OpenAsync(ids, ct), r => SyncRentalDto.ForViewer(r, seesPlaces))
                        : [],
                    x => x.Id)
            };

            return (sections, deleted);
        }

        private async Task<IReadOnlyList<SyncToolDto>> ToolsAsync(IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var tools = await queries.ToolsAsync(ids, ct);
            var last = (await queries.LatestAssignmentsAsync(ids, ct))
                .GroupBy(a => a.ToolId.Value)
                .ToDictionary(g => g.Key, g => g.First());

            return tools.Select(t =>
            {
                last.TryGetValue(t.Id.Value, out var assignment);
                var held = assignment is { ReturnedAt: null };
                return new SyncToolDto(
                    t.Id.Value,
                    t.Model?.ToolTypeId.Value,
                    t.Model?.BrandId.Value,
                    t.ModelId.Value,
                    t.SerialNumber,
                    t.ToolStatusId.Value,
                    t.Price,
                    t.CreatedAt,
                    held ? assignment!.UserId.Value : null,
                    held ? null : assignment?.ReturnedLocationId?.Value,
                    t.Nickname,
                    held ? assignment!.TakenLocationId.Value : null,
                    held ? assignment!.DueAt : null,
                    SystemEntries.ToolMarkCode(t.ToolStatus?.Title));
            }).ToList();
        }

        private async Task<IReadOnlyList<SyncVehicleDto>> VehiclesAsync(IReadOnlyList<Guid>? ids, CancellationToken ct)
        {
            var vehicles = await queries.VehiclesAsync(ids, ct);
            var holders = (await queries.ActiveVehicleAssignmentsAsync(ids, ct))
                .GroupBy(a => a.VehicleId.Value)
                .ToDictionary(g => g.Key, g => g.First().UserId.Value);
            var photos = (await queries.VehiclePhotosAsync(ids, ct))
                .GroupBy(p => p.VehicleId.Value)
                .ToDictionary(g => g.Key, g => g.OrderBy(p => p.UploadDate).First().Id.Value);

            return vehicles.Select(v => new SyncVehicleDto(
                v.Id.Value,
                v.VehicleModelId.Value,
                v.PlateNumber,
                v.Vin,
                v.YearMade,
                v.Price,
                holders.TryGetValue(v.Id.Value, out var holder) ? holder : null,
                photos.TryGetValue(v.Id.Value, out var photo) ? photo : null,
                SystemEntries.VehicleMarkCode(v.Status?.Title))).ToList();
        }
    }
}
