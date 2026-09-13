using Application.Common.Interfaces.Repositories;
using Domain.Models.Vehicles;

namespace Infrastructure.Persistence.Repositories
{
    public class VehicleMaintenanceRepository(ApplicationDbContext context) : IVehicleMaintenanceRepository
    {
        public async Task<VehicleMaintenance> AddAsync(VehicleMaintenance entity, CancellationToken cancellationToken)
        {
            await context.VehicleMaintenance.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleMaintenance> UpdateAsync(VehicleMaintenance entity, CancellationToken cancellationToken)
        {
            context.VehicleMaintenance.Update(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleMaintenance> DeleteAsync(VehicleMaintenance entity, CancellationToken cancellationToken)
        {
            context.VehicleMaintenance.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }
    }
}
