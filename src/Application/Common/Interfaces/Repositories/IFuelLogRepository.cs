using Domain.Models.Vehicles;

namespace Application.Common.Interfaces.Repositories
{
    public interface IFuelLogRepository
    {
        Task<FuelLog> AddAsync(FuelLog entity, CancellationToken cancellationToken);
        Task<FuelLog> UpdateAsync(FuelLog entity, CancellationToken cancellationToken);
        Task<FuelLog> DeleteAsync(FuelLog entity, CancellationToken cancellationToken);
    }
}
