using Domain.Models.Vehicles;
using LanguageExt;

namespace Application.Common.Interfaces.Queries
{
    public interface IVehicleDocumentTypeQueries
    {
        Task<IReadOnlyList<VehicleDocumentType>> GetAllAsync(CancellationToken cancellationToken);
        Task<Option<VehicleDocumentType>> GetByIdAsync(VehicleDocumentTypeId id, CancellationToken cancellationToken);
        Task<Option<VehicleDocumentType>> GetByTitleAsync(string title, CancellationToken cancellationToken);
    }
}
