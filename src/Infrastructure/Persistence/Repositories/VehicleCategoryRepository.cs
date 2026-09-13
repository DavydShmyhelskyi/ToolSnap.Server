using Application.Common.Interfaces.Repositories;
using Domain.Models.Vehicles;

namespace Infrastructure.Persistence.Repositories
{
    public class VehicleCategoryRepository(ApplicationDbContext context) : IVehicleCategoryRepository
    {
        public async Task<VehicleCategory> AddAsync(VehicleCategory entity, CancellationToken cancellationToken)
        {
            await context.VehicleCategories.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleCategory> UpdateAsync(VehicleCategory entity, CancellationToken cancellationToken)
        {
            context.VehicleCategories.Update(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleCategory> DeleteAsync(VehicleCategory entity, CancellationToken cancellationToken)
        {
            context.VehicleCategories.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }
    }
}
