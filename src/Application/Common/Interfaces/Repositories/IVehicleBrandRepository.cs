using Domain.Models.Vehicles;

namespace Application.Common.Interfaces.Repositories
{
    public interface IVehicleBrandRepository
    {
        Task<VehicleBrand> AddAsync(VehicleBrand entity, CancellationToken cancellationToken);
        Task<VehicleBrand> UpdateAsync(VehicleBrand entity, CancellationToken cancellationToken);
        Task<VehicleBrand> DeleteAsync(VehicleBrand entity, CancellationToken cancellationToken);
    }
}
