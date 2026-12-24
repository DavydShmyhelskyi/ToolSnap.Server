using Application.Common.Interfaces.Queries;
using Domain.Models.Vehicles;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class VehicleQueries(ApplicationDbContext context) : IVehicleQueries
    {
        // Модель тягнемо завжди: категорія й бренд техніки читаються через неї.
        private IQueryable<Vehicle> Vehicles =>
            context.Vehicles
                .Include(v => v.Status)
                .Include(v => v.Model)
                    .ThenInclude(m => m!.Category)
                .Include(v => v.Model)
                    .ThenInclude(m => m!.Brand);

        public async Task<IReadOnlyList<Vehicle>> GetAllAsync(CancellationToken cancellationToken)
            => await Vehicles.OrderBy(v => v.PlateNumber).ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<Vehicle>> GetPageAsync(int skip, int take, CancellationToken cancellationToken)
            => await Vehicles
                .OrderBy(v => v.CreatedAt)
                .ThenBy(v => v.Id)
                .Skip(skip)
                .Take(take)
                .ToListAsync(cancellationToken);

        public async Task<int> CountAsync(CancellationToken cancellationToken)
            => await context.Vehicles.CountAsync(cancellationToken);

        public async Task<Option<Vehicle>> GetByPlateOrVinAsync(string key, CancellationToken cancellationToken)
        {
            var normalized = key.Trim().Replace(" ", string.Empty).ToUpper();
            var vehicle = await Vehicles.FirstOrDefaultAsync(
                v => v.PlateNumber == normalized || v.Vin == normalized, cancellationToken);
            return vehicle is null ? Option<Vehicle>.None : Option<Vehicle>.Some(vehicle);
        }

        public async Task<Option<Vehicle>> GetByIdAsync(VehicleId id, CancellationToken cancellationToken)
        {
            var vehicle = await Vehicles.FirstOrDefaultAsync(v => v.Id == id, cancellationToken);
            return vehicle is null ? Option<Vehicle>.None : Option<Vehicle>.Some(vehicle);
        }

        public async Task<IReadOnlyList<Vehicle>> SearchByPlateAsync(
            string query,
            int take,
            CancellationToken cancellationToken)
        {
            // Номери зберігаються у верхньому регістрі без пробілів, але вводять
            // їх як завгодно - тому нормалізуємо запит і шукаємо підрядок.
            var needle = query.Trim().Replace(" ", string.Empty).ToUpper();

            if (needle.Length == 0)
                return [];

            return await Vehicles
                .Where(v =>
                    (v.PlateNumber != null && EF.Functions.Like(v.PlateNumber, $"%{needle}%"))
                    || (v.Vin != null && EF.Functions.Like(v.Vin, $"%{needle}%")))
                .OrderBy(v => v.PlateNumber)
                .Take(take)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<Vehicle>> GetByCategoryAsync(
            VehicleCategoryId categoryId,
            CancellationToken cancellationToken)
            => await Vehicles
                .Where(v => v.Model!.VehicleCategoryId == categoryId)
                .OrderBy(v => v.PlateNumber)
                .ToListAsync(cancellationToken);
    }
}
