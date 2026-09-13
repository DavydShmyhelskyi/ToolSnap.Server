using Domain.Models.Vehicles;

namespace Application.Common.Interfaces.Repositories
{
    public interface IVehicleDocumentRepository
    {
        Task<VehicleDocument> AddAsync(VehicleDocument entity, CancellationToken cancellationToken);
        Task<VehicleDocument> UpdateAsync(VehicleDocument entity, CancellationToken cancellationToken);
        Task<VehicleDocument> DeleteAsync(VehicleDocument entity, CancellationToken cancellationToken);
    }
}
