using Domain.Models.Vehicles;

namespace Application.Common.Interfaces.Repositories
{
    public interface IVehicleCouplingRepository
    {
        Task<VehicleCoupling> AddAsync(VehicleCoupling entity, CancellationToken cancellationToken);
        Task<VehicleCoupling> UpdateAsync(VehicleCoupling entity, CancellationToken cancellationToken);
        Task<VehicleCoupling> DeleteAsync(VehicleCoupling entity, CancellationToken cancellationToken);
    }
}
