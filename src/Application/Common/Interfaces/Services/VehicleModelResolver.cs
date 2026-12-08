using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Domain.Models.Vehicles;
using LanguageExt;

namespace Application.Common.Interfaces.Services
{
    public class VehicleModelResolver(
        IVehicleModelQueries modelQueries,
        IVehicleModelRepository modelRepository,
        IVehicleBrandQueries brandQueries,
        IVehicleBrandRepository brandRepository,
        IVehicleCategoryQueries categoryQueries)
        : IVehicleModelResolver
    {
        public const string GenericBrandTitle = "generic";

        public async Task<Either<VehicleModelResolutionError, VehicleModel>> ResolveAsync(
            VehicleCategoryId categoryId,
            VehicleBrandId? brandId,
            VehicleModelId? modelId,
            CancellationToken cancellationToken)
        {
            var category = await categoryQueries.GetByIdAsync(categoryId, cancellationToken);
            if (category.IsNone)
                return new VehicleModelResolutionError(
                    VehicleModelResolutionErrorKind.CategoryNotFound, categoryId.Value);

            if (modelId is not null)
            {
                var existing = await modelQueries.GetByIdAsync(modelId, cancellationToken);
                if (existing.IsNone)
                    return new VehicleModelResolutionError(
                        VehicleModelResolutionErrorKind.ModelNotFound, modelId.Value);

                var model = existing.Match(m => m, () => throw new InvalidOperationException());

                // Модель несе власні категорію й бренд - вони не можуть
                // суперечити тому, що прислав клієнт.
                if (model.VehicleCategoryId != categoryId)
                    return new VehicleModelResolutionError(
                        VehicleModelResolutionErrorKind.ModelCategoryMismatch, modelId.Value);

                if (brandId is not null && model.VehicleBrandId != brandId)
                    return new VehicleModelResolutionError(
                        VehicleModelResolutionErrorKind.ModelBrandMismatch, modelId.Value);

                return model;
            }

            // Узагальнена модель належить компанії лише тоді, коли її власними є
            // бренд або категорія; інакше вона системна.
            Guid? brandOwner = null;
            if (brandId is not null)
            {
                var brand = await brandQueries.GetByIdAsync(brandId, cancellationToken);
                if (brand.IsNone)
                    return new VehicleModelResolutionError(
                        VehicleModelResolutionErrorKind.BrandNotFound, brandId.Value);

                brand.IfSome(b => brandOwner = b.CompanyId);
            }
            else
            {
                var genericBrand = await GetOrCreateGenericBrandAsync(cancellationToken);
                brandId = genericBrand.Id;
            }

            var generic = await modelQueries.GetGenericAsync(brandId, categoryId, cancellationToken);
            if (generic.IsSome)
                return generic.Match(m => m, () => throw new InvalidOperationException());

            var categoryTitle = category.Match(c => c.Title, () => string.Empty);
            var created = VehicleModel.New(
                $"{categoryTitle} (generic)",
                brandId,
                categoryId,
                isGeneric: true);
            category.IfSome(x => created.CompanyId = x.CompanyId);
            created.CompanyId ??= brandOwner;

            return await modelRepository.AddAsync(created, cancellationToken);
        }

        public async Task<VehicleBrand> GetOrCreateGenericBrandAsync(CancellationToken cancellationToken)
        {
            var existing = await brandQueries.GetByTitleAsync(GenericBrandTitle, cancellationToken);
            if (existing.IsSome)
                return existing.Match(b => b, () => throw new InvalidOperationException());

            return await brandRepository.AddAsync(VehicleBrand.New(GenericBrandTitle), cancellationToken);
        }
    }
}
