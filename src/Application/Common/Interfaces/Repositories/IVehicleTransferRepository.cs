using Domain.Models.Vehicles;

namespace Application.Common.Interfaces.Repositories
{
    public interface IVehicleTransferRepository
    {
        Task<VehicleTransfer> AddAsync(VehicleTransfer entity, CancellationToken cancellationToken);
        Task<VehicleTransfer> UpdateAsync(VehicleTransfer entity, CancellationToken cancellationToken);
        /// <summary>Скасовує запит на передачу, що чекає відповіді: закріплення вже закрито.</summary>
        Task CancelForAssignmentAsync(VehicleAssignmentId assignmentId, CancellationToken cancellationToken);
        Task<VehicleTransfer> DeleteAsync(VehicleTransfer entity, CancellationToken cancellationToken);
    }
}
