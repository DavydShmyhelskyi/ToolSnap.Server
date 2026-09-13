using Application.Common.Interfaces.Repositories;
using Domain.Models.Vehicles;

namespace Infrastructure.Persistence.Repositories
{
    public class VehicleStatusRepository(ApplicationDbContext context) : IVehicleStatusRepository
    {
        public async Task<VehicleStatus> AddAsync(VehicleStatus entity, CancellationToken cancellationToken)
        {
            await context.VehicleStatuses.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleStatus> UpdateAsync(VehicleStatus entity, CancellationToken cancellationToken)
        {
            context.VehicleStatuses.Update(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleStatus> DeleteAsync(VehicleStatus entity, CancellationToken cancellationToken)
        {
            context.VehicleStatuses.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }
    }
}
