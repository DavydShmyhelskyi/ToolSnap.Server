using Application.Common.Interfaces.Repositories;
using Domain.Models.Vehicles;

namespace Infrastructure.Persistence.Repositories
{
    public class VehicleDocumentRepository(ApplicationDbContext context) : IVehicleDocumentRepository
    {
        public async Task<VehicleDocument> AddAsync(VehicleDocument entity, CancellationToken cancellationToken)
        {
            await context.VehicleDocuments.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleDocument> UpdateAsync(VehicleDocument entity, CancellationToken cancellationToken)
        {
            context.VehicleDocuments.Update(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleDocument> DeleteAsync(VehicleDocument entity, CancellationToken cancellationToken)
        {
            context.VehicleDocuments.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }
    }
}
