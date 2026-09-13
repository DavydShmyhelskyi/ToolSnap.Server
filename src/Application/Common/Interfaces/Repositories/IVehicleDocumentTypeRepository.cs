using Domain.Models.Vehicles;

namespace Application.Common.Interfaces.Repositories
{
    public interface IVehicleDocumentTypeRepository
    {
        Task<VehicleDocumentType> AddAsync(VehicleDocumentType entity, CancellationToken cancellationToken);
        Task<VehicleDocumentType> UpdateAsync(VehicleDocumentType entity, CancellationToken cancellationToken);
        Task<VehicleDocumentType> DeleteAsync(VehicleDocumentType entity, CancellationToken cancellationToken);
    }
}
