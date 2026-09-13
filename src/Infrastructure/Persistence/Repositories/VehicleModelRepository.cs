using Application.Common.Interfaces.Repositories;
using Domain.Models.Vehicles;

namespace Infrastructure.Persistence.Repositories
{
    public class VehicleModelRepository(ApplicationDbContext context) : IVehicleModelRepository
    {
        public async Task<VehicleModel> AddAsync(VehicleModel entity, CancellationToken cancellationToken)
        {
            await context.VehicleModels.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleModel> UpdateAsync(VehicleModel entity, CancellationToken cancellationToken)
        {
            context.VehicleModels.Update(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleModel> DeleteAsync(VehicleModel entity, CancellationToken cancellationToken)
        {
            context.VehicleModels.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }
    }
}
