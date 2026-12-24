using Domain.Models.Users;
using Domain.Models.Vehicles;
using LanguageExt;

namespace Application.Common.Interfaces.Queries
{
    /// <summary>
    /// Читання операцій із технікою: закріплення, передачі, зчіпки, ТО,
    /// документи та заправки. Зібрані разом, бо всі крутяться навколо Vehicle.
    /// </summary>
    public interface IVehicleOperationQueries
    {
        // закріплення
        Task<IReadOnlyList<VehicleAssignment>> GetAssignmentsAsync(CancellationToken cancellationToken);
        Task<IReadOnlyList<VehicleAssignment>> GetAssignmentsPageAsync(int skip, int take, CancellationToken cancellationToken);
        Task<int> CountAssignmentsAsync(CancellationToken cancellationToken);
        Task<IReadOnlyList<VehicleTransfer>> GetTransfersPageAsync(int skip, int take, CancellationToken cancellationToken);
        Task<int> CountTransfersAsync(CancellationToken cancellationToken);
        Task<IReadOnlyList<FuelLog>> GetFuelLogsPageAsync(int skip, int take, CancellationToken cancellationToken);
        Task<int> CountFuelLogsAsync(CancellationToken cancellationToken);
        Task<Option<VehicleAssignment>> GetAssignmentByIdAsync(VehicleAssignmentId id, CancellationToken cancellationToken);
        /// <summary>Коли техніку повернули востаннє.</summary>
        Task<DateTime?> LastReturnedAtAsync(VehicleId vehicleId, CancellationToken cancellationToken);
        Task<Option<VehicleAssignment>> GetActiveAssignmentAsync(VehicleId vehicleId, CancellationToken cancellationToken);
        Task<IReadOnlyList<VehicleAssignment>> GetAssignmentsByUserAsync(UserId userId, CancellationToken cancellationToken);

        // передачі
        Task<IReadOnlyList<VehicleTransfer>> GetTransfersAsync(CancellationToken cancellationToken);
        /// <summary>Передачі, де користувач — відправник або отримувач.</summary>
        Task<IReadOnlyList<VehicleTransfer>> GetTransfersForUserAsync(UserId userId, CancellationToken cancellationToken);
        Task<Option<VehicleTransfer>> GetTransferByIdAsync(VehicleTransferId id, CancellationToken cancellationToken);
        Task<Option<VehicleTransfer>> GetPendingTransferAsync(VehicleAssignmentId assignmentId, CancellationToken cancellationToken);

        // зчіпки
        Task<IReadOnlyList<VehicleCoupling>> GetCouplingsAsync(CancellationToken cancellationToken);
        Task<Option<VehicleCoupling>> GetCouplingByIdAsync(VehicleCouplingId id, CancellationToken cancellationToken);
        Task<Option<VehicleCoupling>> GetActiveCouplingAsync(VehicleId vehicleId, CancellationToken cancellationToken);

        // обслуговування
        Task<IReadOnlyList<VehicleMaintenance>> GetMaintenanceAsync(CancellationToken cancellationToken);
        Task<Option<VehicleMaintenance>> GetMaintenanceByIdAsync(VehicleMaintenanceId id, CancellationToken cancellationToken);

        /// <summary>Поточне напрацювання = максимум із подій (на самій техніці не зберігається).</summary>
        Task<int?> GetCurrentUsageAsync(VehicleId vehicleId, CancellationToken cancellationToken);

        // документи
        Task<IReadOnlyList<VehicleDocument>> GetDocumentsAsync(CancellationToken cancellationToken);
        Task<Option<VehicleDocument>> GetDocumentByIdAsync(VehicleDocumentId id, CancellationToken cancellationToken);
        Task<IReadOnlyList<VehicleDocument>> GetExpiringDocumentsAsync(DateTime threshold, CancellationToken cancellationToken);

        // заправки
        Task<int> CountOverdueAssignmentsAsync(CancellationToken cancellationToken);
        Task<int> CountOpenAssignmentsAsync(CancellationToken cancellationToken);
        Task<int> CountPendingFuelLogsAsync(CancellationToken cancellationToken);

        /// <summary>Підтверджені заправки з указаної дати: лише коли й на яку суму.</summary>
        Task<IReadOnlyList<(DateTime At, decimal Amount)>> GetFuelCostsAsync(DateTime from, CancellationToken cancellationToken);

        Task<IReadOnlyList<FuelLog>> GetFuelLogsAsync(CancellationToken cancellationToken);
        /// <summary>Заправки, які вніс користувач.</summary>
        Task<IReadOnlyList<FuelLog>> GetFuelLogsByUserAsync(UserId userId, CancellationToken cancellationToken);
        Task<Option<FuelLog>> GetFuelLogByIdAsync(FuelLogId id, CancellationToken cancellationToken);
        Task<IReadOnlyList<FuelLog>> GetPendingFuelLogsAsync(CancellationToken cancellationToken);
    }
}
