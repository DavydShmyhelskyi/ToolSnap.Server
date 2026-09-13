using Application.Common.Interfaces.Repositories;
using Domain.Models.Vehicles;

namespace Infrastructure.Persistence.Repositories
{
    public class VehicleBrandRepository(ApplicationDbContext context) : IVehicleBrandRepository
    {
        public async Task<VehicleBrand> AddAsync(VehicleBrand entity, CancellationToken cancellationToken)
        {
            await context.VehicleBrands.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleBrand> UpdateAsync(VehicleBrand entity, CancellationToken cancellationToken)
        {
            context.VehicleBrands.Update(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleBrand> DeleteAsync(VehicleBrand entity, CancellationToken cancellationToken)
        {
            context.VehicleBrands.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }
    }
}
