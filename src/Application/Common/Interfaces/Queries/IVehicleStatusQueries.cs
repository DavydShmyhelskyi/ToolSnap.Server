using Domain.Models.Vehicles;
using LanguageExt;

namespace Application.Common.Interfaces.Queries
{
    public interface IVehicleStatusQueries
    {
        Task<IReadOnlyList<VehicleStatus>> GetAllAsync(CancellationToken cancellationToken);
        Task<Option<VehicleStatus>> GetByIdAsync(VehicleStatusId id, CancellationToken cancellationToken);
        Task<Option<VehicleStatus>> GetByTitleAsync(string title, CancellationToken cancellationToken);
    }
}
