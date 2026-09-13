using Application.Common.Interfaces.Repositories;
using Domain.Models.Vehicles;

namespace Infrastructure.Persistence.Repositories
{
    public class VehicleAssignmentRepository(ApplicationDbContext context) : IVehicleAssignmentRepository
    {
        public async Task<VehicleAssignment> AddAsync(VehicleAssignment entity, CancellationToken cancellationToken)
        {
            await context.VehicleAssignments.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleAssignment> UpdateAsync(VehicleAssignment entity, CancellationToken cancellationToken)
        {
            context.VehicleAssignments.Update(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleAssignment> DeleteAsync(VehicleAssignment entity, CancellationToken cancellationToken)
        {
            context.VehicleAssignments.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }
    }
}
