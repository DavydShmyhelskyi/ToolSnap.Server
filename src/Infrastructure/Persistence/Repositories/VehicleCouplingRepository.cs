using Application.Common.Interfaces.Repositories;
using Domain.Models.Vehicles;

namespace Infrastructure.Persistence.Repositories
{
    public class VehicleCouplingRepository(ApplicationDbContext context) : IVehicleCouplingRepository
    {
        public async Task<VehicleCoupling> AddAsync(VehicleCoupling entity, CancellationToken cancellationToken)
        {
            await context.VehicleCouplings.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleCoupling> UpdateAsync(VehicleCoupling entity, CancellationToken cancellationToken)
        {
            context.VehicleCouplings.Update(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleCoupling> DeleteAsync(VehicleCoupling entity, CancellationToken cancellationToken)
        {
            context.VehicleCouplings.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }
    }
}
