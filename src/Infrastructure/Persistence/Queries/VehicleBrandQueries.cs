using Application.Common.Interfaces.Queries;
using Domain.Models.Vehicles;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class VehicleBrandQueries(ApplicationDbContext context) : IVehicleBrandQueries
    {
        public async Task<IReadOnlyList<VehicleBrand>> GetAllAsync(CancellationToken cancellationToken)
            => await context.VehicleBrands.OrderBy(x => x.Title).ToListAsync(cancellationToken);

        public async Task<Option<VehicleBrand>> GetByIdAsync(VehicleBrandId id, CancellationToken cancellationToken)
        {
            var entity = await context.VehicleBrands.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            return entity is null ? Option<VehicleBrand>.None : Option<VehicleBrand>.Some(entity);
        }

        public async Task<Option<VehicleBrand>> GetByTitleAsync(string title, CancellationToken cancellationToken)
        {
            var normalized = title.Trim().ToLower();
            var entity = await context.VehicleBrands.FirstOrDefaultAsync(x => x.Title == normalized, cancellationToken);
            return entity is null ? Option<VehicleBrand>.None : Option<VehicleBrand>.Some(entity);
        }
    }
}
