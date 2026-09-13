using Application.Common.Interfaces.Queries;
using Domain.Models.Vehicles;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class VehicleCategoryQueries(ApplicationDbContext context) : IVehicleCategoryQueries
    {
        public async Task<IReadOnlyList<VehicleCategory>> GetAllAsync(CancellationToken cancellationToken)
            => await context.VehicleCategories.OrderBy(x => x.Title).ToListAsync(cancellationToken);

        public async Task<Option<VehicleCategory>> GetByIdAsync(VehicleCategoryId id, CancellationToken cancellationToken)
        {
            var entity = await context.VehicleCategories.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            return entity is null ? Option<VehicleCategory>.None : Option<VehicleCategory>.Some(entity);
        }

        public async Task<Option<VehicleCategory>> GetByTitleAsync(string title, CancellationToken cancellationToken)
        {
            var normalized = title.Trim().ToLower();
            var entity = await context.VehicleCategories.FirstOrDefaultAsync(x => x.Title == normalized, cancellationToken);
            return entity is null ? Option<VehicleCategory>.None : Option<VehicleCategory>.Some(entity);
        }
    }
}
