using Domain.Models.Vehicles;

namespace Application.Common.Interfaces.Repositories
{
    public interface IVehicleStatusRepository
    {
        Task<VehicleStatus> AddAsync(VehicleStatus entity, CancellationToken cancellationToken);
        Task<VehicleStatus> UpdateAsync(VehicleStatus entity, CancellationToken cancellationToken);
        Task<VehicleStatus> DeleteAsync(VehicleStatus entity, CancellationToken cancellationToken);
    }
}
