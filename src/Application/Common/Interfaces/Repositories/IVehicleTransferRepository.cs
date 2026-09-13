using Domain.Models.Vehicles;

namespace Application.Common.Interfaces.Repositories
{
    public interface IVehicleTransferRepository
    {
        Task<VehicleTransfer> AddAsync(VehicleTransfer entity, CancellationToken cancellationToken);
        Task<VehicleTransfer> UpdateAsync(VehicleTransfer entity, CancellationToken cancellationToken);
        Task<VehicleTransfer> DeleteAsync(VehicleTransfer entity, CancellationToken cancellationToken);
    }
}
