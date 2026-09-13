using Domain.Models.Vehicles;
using LanguageExt;

namespace Application.Common.Interfaces.Queries
{
    public interface IVehicleQueries
    {
        Task<IReadOnlyList<Vehicle>> GetAllAsync(CancellationToken cancellationToken);
        Task<IReadOnlyList<Vehicle>> GetPageAsync(int skip, int take, CancellationToken cancellationToken);
        Task<int> CountAsync(CancellationToken cancellationToken);
        Task<Option<Vehicle>> GetByIdAsync(VehicleId id, CancellationToken cancellationToken);

        /// <summary>
        /// Пошук за частиною держномера або VIN: ILIKE '%запит%'. Саме так
        /// водій обирає авто - вписує кілька цифр і тицяє на фото.
        /// </summary>
        Task<IReadOnlyList<Vehicle>> SearchByPlateAsync(string query, int take, CancellationToken cancellationToken);

        Task<IReadOnlyList<Vehicle>> GetByCategoryAsync(VehicleCategoryId categoryId, CancellationToken cancellationToken);
    }
}
