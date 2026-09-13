using Domain.Models.Vehicles;

namespace Application.Common.Interfaces.Repositories
{
    public interface IVehiclePhotoRepository
    {
        Task<VehiclePhoto> AddAsync(VehiclePhoto entity, CancellationToken cancellationToken);
        Task<VehiclePhoto> UpdateAsync(VehiclePhoto entity, CancellationToken cancellationToken);
        Task<VehiclePhoto> DeleteAsync(VehiclePhoto entity, CancellationToken cancellationToken);
    }
}
