using Domain.Models.Vehicles;
using LanguageExt;

namespace Application.Common.Interfaces.Services
{
    /// <summary>
    /// Єдина точка, де (категорія, бренд, модель) перетворюються на VehicleModelId.
    /// Техніка не має власних category_id/brand_id, тому будь-який виклик, що
    /// приймає їх від клієнта, проходить сюди.
    /// </summary>
    public interface IVehicleModelResolver
    {
        Task<Either<VehicleModelResolutionError, VehicleModel>> ResolveAsync(
            VehicleCategoryId categoryId,
            VehicleBrandId? brandId,
            VehicleModelId? modelId,
            CancellationToken cancellationToken);

        Task<VehicleBrand> GetOrCreateGenericBrandAsync(CancellationToken cancellationToken);
    }

    public enum VehicleModelResolutionErrorKind
    {
        CategoryNotFound,
        BrandNotFound,
        ModelNotFound,
        ModelCategoryMismatch,
        ModelBrandMismatch
    }

    public record VehicleModelResolutionError(VehicleModelResolutionErrorKind Kind, Guid Id);
}
