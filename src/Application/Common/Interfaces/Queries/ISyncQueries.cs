using Domain.Models.Locations;
using Domain.Models.Sync;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolInfo;
using Domain.Models.ToolLiabilities;
using Domain.Models.Tools;
using Domain.Models.ToolTransfers;
using Domain.Models.Users;
using Domain.Models.Vehicles;

namespace Application.Common.Interfaces.Queries;

public record ChangedEntity(string Section, Guid Id);

/// <summary>
/// Дані для локальної бази телефона. <c>ids = null</c> — усе доступне користувачу,
/// інакше лише названі записи; ті, що не повернулися, телефон видаляє.
/// </summary>
public interface ISyncQueries
{
    Task<long> CurrentCursorAsync(CancellationToken cancellationToken);

    /// <summary>Зміни з транзакцій до цієї межі з журналу вже видалені.</summary>
    Task<long> PurgedThroughAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ChangedEntity>> ChangesSinceAsync(
        long cursor, Guid companyId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ToolType>> ToolTypesAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<Brand>> BrandsAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<Model>> ModelsAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<VehicleBrand>> VehicleBrandsAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<VehicleCategory>> VehicleCategoriesAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<VehicleModel>> VehicleModelsAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<Location>> LocationsAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<User>> UsersAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<Tool>> ToolsAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);

    /// <summary>Останнє призначення кожного інструмента: де він зараз.</summary>
    Task<IReadOnlyList<ToolAssignment>> LatestAssignmentsAsync(
        IReadOnlyList<Guid>? toolIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<ToolAssignment>> AssignmentsAsync(
        UserId userId, IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<ToolTransfer>> TransfersAsync(
        UserId userId, IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);

    /// <summary>Лише підтверджені адміністратором записи самого працівника.</summary>
    Task<IReadOnlyList<ToolLiability>> LiabilitiesAsync(
        UserId userId, IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<Vehicle>> VehiclesAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<VehicleAssignment>> ActiveVehicleAssignmentsAsync(
        IReadOnlyList<Guid>? vehicleIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<VehiclePhoto>> VehiclePhotosAsync(
        IReadOnlyList<Guid>? vehicleIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<VehicleAssignment>> VehicleAssignmentsAsync(
        UserId userId, IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<VehicleTransfer>> VehicleTransfersAsync(
        UserId userId, IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<FuelLog>> FuelLogsAsync(
        UserId userId, IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);

    /// <summary>Дії з телефонів, на які варто глянути адміністратору.</summary>
    Task<IReadOnlyList<SyncAction>> ProblemsAsync(CancellationToken cancellationToken);

    Task<SyncAction?> FindActionAsync(Guid id, CancellationToken cancellationToken);
}
