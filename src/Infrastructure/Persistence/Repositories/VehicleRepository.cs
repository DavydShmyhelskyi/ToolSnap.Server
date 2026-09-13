using Application.Common.Interfaces.Repositories;
using Domain.Models.Vehicles;

namespace Infrastructure.Persistence.Repositories
{
    public class VehicleRepository(ApplicationDbContext context) : IVehicleRepository
    {
        public async Task<Vehicle> AddAsync(Vehicle entity, CancellationToken cancellationToken)
        {
            await context.Vehicles.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<Vehicle> UpdateAsync(Vehicle entity, CancellationToken cancellationToken)
        {
            context.Vehicles.Update(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<Vehicle> DeleteAsync(Vehicle entity, CancellationToken cancellationToken)
        {
            context.Vehicles.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }
    }
}
