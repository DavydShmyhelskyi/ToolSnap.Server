using Application.Common.Interfaces.Repositories;
using Domain.Models.Vehicles;

namespace Infrastructure.Persistence.Repositories
{
    public class FuelLogRepository(ApplicationDbContext context) : IFuelLogRepository
    {
        public async Task<FuelLog> AddAsync(FuelLog entity, CancellationToken cancellationToken)
        {
            await context.FuelLogs.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<FuelLog> UpdateAsync(FuelLog entity, CancellationToken cancellationToken)
        {
            context.FuelLogs.Update(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<FuelLog> DeleteAsync(FuelLog entity, CancellationToken cancellationToken)
        {
            context.FuelLogs.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }
    }
}
