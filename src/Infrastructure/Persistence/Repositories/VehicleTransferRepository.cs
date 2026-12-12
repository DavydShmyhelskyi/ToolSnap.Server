using Application.Common.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;
using Domain.Models.Vehicles;

namespace Infrastructure.Persistence.Repositories
{
    public class VehicleTransferRepository(ApplicationDbContext context) : IVehicleTransferRepository
    {
        public async Task<VehicleTransfer> AddAsync(VehicleTransfer entity, CancellationToken cancellationToken)
        {
            await context.VehicleTransfers.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<VehicleTransfer> UpdateAsync(VehicleTransfer entity, CancellationToken cancellationToken)
        {
            context.VehicleTransfers.Update(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task CancelForAssignmentAsync(
            VehicleAssignmentId assignmentId, CancellationToken cancellationToken)
        {
            var pending = await context.VehicleTransfers
                .Where(t => t.VehicleAssignmentId == assignmentId && t.Status == VehicleTransferStatus.Pending)
                .ToListAsync(cancellationToken);
            foreach (var transfer in pending)
                transfer.Cancel();
            await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<VehicleTransfer> DeleteAsync(VehicleTransfer entity, CancellationToken cancellationToken)
        {
            context.VehicleTransfers.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }
    }
}
