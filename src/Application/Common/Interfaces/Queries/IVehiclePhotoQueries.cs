using Domain.Models.ToolPhotos;
using Domain.Models.Vehicles;
using LanguageExt;

namespace Application.Common.Interfaces.Queries
{
    public interface IVehiclePhotoQueries
    {
        Task<IReadOnlyList<VehiclePhoto>> GetAllAsync(CancellationToken cancellationToken);

        /// <summary>Фото для мініатюри в списку: спереду, а якщо такого немає — найновіше.</summary>
        Task<VehiclePhoto?> GetCoverAsync(VehicleId vehicleId, CancellationToken cancellationToken);
        Task<Option<VehiclePhoto>> GetByIdAsync(VehiclePhotoId id, CancellationToken cancellationToken);
        Task<IReadOnlyList<VehiclePhoto>> GetByVehicleAsync(VehicleId vehicleId, CancellationToken cancellationToken);
        Task<Option<VehiclePhoto>> GetByVehicleAndTypeAsync(
            VehicleId vehicleId,
            PhotoTypeId photoTypeId,
            CancellationToken cancellationToken);
    }
}
