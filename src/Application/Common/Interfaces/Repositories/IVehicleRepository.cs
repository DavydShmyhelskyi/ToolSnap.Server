using Domain.Models.Vehicles;

namespace Application.Common.Interfaces.Repositories
{
    public interface IVehicleRepository
    {
        Task<Vehicle> AddAsync(Vehicle entity, CancellationToken cancellationToken);
        Task<Vehicle> UpdateAsync(Vehicle entity, CancellationToken cancellationToken);
        Task<Vehicle> DeleteAsync(Vehicle entity, CancellationToken cancellationToken);
    }
}
