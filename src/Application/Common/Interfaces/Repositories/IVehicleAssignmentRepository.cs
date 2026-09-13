using Domain.Models.Vehicles;

namespace Application.Common.Interfaces.Repositories
{
    public interface IVehicleAssignmentRepository
    {
        Task<VehicleAssignment> AddAsync(VehicleAssignment entity, CancellationToken cancellationToken);
        Task<VehicleAssignment> UpdateAsync(VehicleAssignment entity, CancellationToken cancellationToken);
        Task<VehicleAssignment> DeleteAsync(VehicleAssignment entity, CancellationToken cancellationToken);
    }
}
