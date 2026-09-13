using Domain.Models.Vehicles;
using LanguageExt;

namespace Application.Common.Interfaces.Queries
{
    public interface IVehicleBrandQueries
    {
        Task<IReadOnlyList<VehicleBrand>> GetAllAsync(CancellationToken cancellationToken);
        Task<Option<VehicleBrand>> GetByIdAsync(VehicleBrandId id, CancellationToken cancellationToken);
        Task<Option<VehicleBrand>> GetByTitleAsync(string title, CancellationToken cancellationToken);
    }
}
