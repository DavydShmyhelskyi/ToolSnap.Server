using Domain.Models.Vehicles;

namespace Application.Common.Interfaces.Repositories
{
    public interface IVehicleModelRepository
    {
        Task<VehicleModel> AddAsync(VehicleModel entity, CancellationToken cancellationToken);
        Task<VehicleModel> UpdateAsync(VehicleModel entity, CancellationToken cancellationToken);
        Task<VehicleModel> DeleteAsync(VehicleModel entity, CancellationToken cancellationToken);
    }
}
