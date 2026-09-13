using Domain.Models.Vehicles;

namespace Application.Common.Interfaces.Repositories
{
    public interface IVehicleCategoryRepository
    {
        Task<VehicleCategory> AddAsync(VehicleCategory entity, CancellationToken cancellationToken);
        Task<VehicleCategory> UpdateAsync(VehicleCategory entity, CancellationToken cancellationToken);
        Task<VehicleCategory> DeleteAsync(VehicleCategory entity, CancellationToken cancellationToken);
    }
}
