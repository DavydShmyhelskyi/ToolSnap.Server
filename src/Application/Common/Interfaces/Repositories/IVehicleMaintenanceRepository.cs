using Domain.Models.Vehicles;

namespace Application.Common.Interfaces.Repositories
{
    public interface IVehicleMaintenanceRepository
    {
        Task<VehicleMaintenance> AddAsync(VehicleMaintenance entity, CancellationToken cancellationToken);
        Task<VehicleMaintenance> UpdateAsync(VehicleMaintenance entity, CancellationToken cancellationToken);
        Task<VehicleMaintenance> DeleteAsync(VehicleMaintenance entity, CancellationToken cancellationToken);
    }
}
