using Application.Common.Interfaces.Repositories;
using Domain.Models.Vehicles;

namespace Infrastructure.Persistence.Repositories
{
    public class VehicleDocumentTypeRepository(ApplicationDbContext context) : IVehicleDocumentTypeRepository
    {
        public async Task<VehicleDocumentType> AddAsync(VehicleDocumentType entity, CancellationToken cancellationToken)
        {
            await context.VehicleDocumentTypes.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleDocumentType> UpdateAsync(VehicleDocumentType entity, CancellationToken cancellationToken)
        {
            context.VehicleDocumentTypes.Update(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleDocumentType> DeleteAsync(VehicleDocumentType entity, CancellationToken cancellationToken)
        {
            context.VehicleDocumentTypes.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }
    }
}
