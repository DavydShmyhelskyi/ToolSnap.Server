using Domain.Models.Vehicles;
using LanguageExt;

namespace Application.Common.Interfaces.Queries
{
    public interface IVehicleModelQueries
    {
        Task<IReadOnlyList<VehicleModel>> GetAllAsync(CancellationToken cancellationToken);
        Task<Option<VehicleModel>> GetByIdAsync(VehicleModelId id, CancellationToken cancellationToken);

        /// <summary>Модель за бізнес-ключем (бренд, категорія, назва).</summary>
        Task<Option<VehicleModel>> GetByKeyAsync(
            VehicleBrandId brandId,
            VehicleCategoryId categoryId,
            string title,
            CancellationToken cancellationToken);

        /// <summary>Заглушка «категорія (generic)» для пари (бренд, категорія).</summary>
        Task<Option<VehicleModel>> GetGenericAsync(
            VehicleBrandId brandId,
            VehicleCategoryId categoryId,
            CancellationToken cancellationToken);
    }
}
