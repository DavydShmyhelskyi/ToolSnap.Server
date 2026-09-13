using Domain.Models.Vehicles;
using LanguageExt;

namespace Application.Common.Interfaces.Queries
{
    public interface IVehicleCategoryQueries
    {
        Task<IReadOnlyList<VehicleCategory>> GetAllAsync(CancellationToken cancellationToken);
        Task<Option<VehicleCategory>> GetByIdAsync(VehicleCategoryId id, CancellationToken cancellationToken);
        Task<Option<VehicleCategory>> GetByTitleAsync(string title, CancellationToken cancellationToken);
    }
}
