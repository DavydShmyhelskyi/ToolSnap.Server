using Application.Common.Interfaces.Queries;
using Domain.Models.Vehicles;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class VehicleStatusQueries(ApplicationDbContext context) : IVehicleStatusQueries
    {
        public async Task<IReadOnlyList<VehicleStatus>> GetAllAsync(CancellationToken cancellationToken)
            => await context.VehicleStatuses.OrderBy(x => x.Title).ToListAsync(cancellationToken);

        public async Task<Option<VehicleStatus>> GetByIdAsync(VehicleStatusId id, CancellationToken cancellationToken)
        {
            var entity = await context.VehicleStatuses.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            return entity is null ? Option<VehicleStatus>.None : Option<VehicleStatus>.Some(entity);
        }

        public async Task<Option<VehicleStatus>> GetByTitleAsync(string title, CancellationToken cancellationToken)
        {
            var normalized = title.Trim().ToLower();
            var entity = await context.VehicleStatuses.FirstOrDefaultAsync(x => x.Title == normalized, cancellationToken);
            return entity is null ? Option<VehicleStatus>.None : Option<VehicleStatus>.Some(entity);
        }
    }
}
