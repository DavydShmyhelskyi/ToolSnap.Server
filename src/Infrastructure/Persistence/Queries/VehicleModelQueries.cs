using Application.Common.Interfaces.Queries;
using Domain.Models.Vehicles;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class VehicleModelQueries(ApplicationDbContext context) : IVehicleModelQueries
    {
        // Бренд і категорія потрібні кожному читанню: саме з них DTO бере
        // категорію техніки.
        private IQueryable<VehicleModel> Models =>
            context.VehicleModels.Include(m => m.Brand).Include(m => m.Category);

        public async Task<IReadOnlyList<VehicleModel>> GetAllAsync(CancellationToken cancellationToken)
            => await Models.OrderBy(m => m.Title).ToListAsync(cancellationToken);

        public async Task<Option<VehicleModel>> GetByIdAsync(VehicleModelId id, CancellationToken cancellationToken)
        {
            var model = await Models.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
            return model is null ? Option<VehicleModel>.None : Option<VehicleModel>.Some(model);
        }

        public async Task<Option<VehicleModel>> GetByKeyAsync(
            VehicleBrandId brandId,
            VehicleCategoryId categoryId,
            string title,
            CancellationToken cancellationToken)
        {
            var normalized = title.Trim().ToLower();
            var model = await Models.FirstOrDefaultAsync(
                m => m.VehicleBrandId == brandId
                     && m.VehicleCategoryId == categoryId
                     && m.Title == normalized,
                cancellationToken);

            return model is null ? Option<VehicleModel>.None : Option<VehicleModel>.Some(model);
        }

        public async Task<Option<VehicleModel>> GetGenericAsync(
            VehicleBrandId brandId,
            VehicleCategoryId categoryId,
            CancellationToken cancellationToken)
        {
            var model = await Models.FirstOrDefaultAsync(
                m => m.VehicleBrandId == brandId && m.VehicleCategoryId == categoryId && m.IsGeneric,
                cancellationToken);

            return model is null ? Option<VehicleModel>.None : Option<VehicleModel>.Some(model);
        }
    }
}
