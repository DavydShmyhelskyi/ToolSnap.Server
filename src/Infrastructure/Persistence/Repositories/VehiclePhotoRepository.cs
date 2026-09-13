using Application.Common.Interfaces.Repositories;
using Domain.Models.Vehicles;

namespace Infrastructure.Persistence.Repositories
{
    public class VehiclePhotoRepository(ApplicationDbContext context) : IVehiclePhotoRepository
    {
        public async Task<VehiclePhoto> AddAsync(VehiclePhoto entity, CancellationToken cancellationToken)
        {
            await context.VehiclePhotos.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehiclePhoto> UpdateAsync(VehiclePhoto entity, CancellationToken cancellationToken)
        {
            context.VehiclePhotos.Update(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehiclePhoto> DeleteAsync(VehiclePhoto entity, CancellationToken cancellationToken)
        {
            context.VehiclePhotos.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }
    }
}
