using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Domain.Models.ToolInfo;
using LanguageExt;

namespace Application.Common.Interfaces.Services
{
    public class ModelResolver(
        IModelQueries modelQueries,
        IModelRepository modelRepository,
        IBrandQueries brandQueries,
        IBrandRepository brandRepository,
        IToolTypeQueries toolTypeQueries)
        : IModelResolver
    {
        public const string GenericBrandTitle = "generic";

        public async Task<Either<ModelResolutionError, Model>> ResolveAsync(
            ToolTypeId toolTypeId,
            BrandId? brandId,
            ModelId? modelId,
            CancellationToken cancellationToken)
        {
            var toolType = await toolTypeQueries.GetByIdAsync(toolTypeId, cancellationToken);
            if (toolType.IsNone)
                return new ModelResolutionError(ModelResolutionErrorKind.ToolTypeNotFound, toolTypeId.Value);

            if (modelId is not null)
            {
                var existing = await modelQueries.GetByIdAsync(modelId, cancellationToken);
                if (existing.IsNone)
                    return new ModelResolutionError(ModelResolutionErrorKind.ModelNotFound, modelId.Value);

                var model = existing.Match(m => m, () => throw new InvalidOperationException());

                // Модель несе власні тип і бренд — вони не можуть суперечити тому,
                // що прислав клієнт, інакше інструмент опинився б не в тому типі.
                if (model.ToolTypeId != toolTypeId)
                    return new ModelResolutionError(ModelResolutionErrorKind.ModelTypeMismatch, modelId.Value);

                if (brandId is not null && model.BrandId != brandId)
                    return new ModelResolutionError(ModelResolutionErrorKind.ModelBrandMismatch, modelId.Value);

                return model;
            }

            // Моделі немає — беремо (або створюємо) узагальнену модель типу.
            // Узагальнена модель належить компанії лише тоді, коли її власними є
            // бренд або тип; інакше вона системна.
            Guid? brandOwner = null;
            if (brandId is not null)
            {
                var brand = await brandQueries.GetByIdAsync(brandId, cancellationToken);
                if (brand.IsNone)
                    return new ModelResolutionError(ModelResolutionErrorKind.BrandNotFound, brandId.Value);

                brand.IfSome(b => brandOwner = b.CompanyId);
            }
            else
            {
                var genericBrand = await GetOrCreateGenericBrandAsync(cancellationToken);
                brandId = genericBrand.Id;
            }

            var generic = await modelQueries.GetGenericAsync(brandId, toolTypeId, cancellationToken);
            if (generic.IsSome)
                return generic.Match(m => m, () => throw new InvalidOperationException());

            var typeTitle = toolType.Match(t => t.Title, () => string.Empty);
            var created = Model.New(
                $"{typeTitle} (generic)",
                brandId,
                toolTypeId,
                isGeneric: true);
            toolType.IfSome(x => created.CompanyId = x.CompanyId);
            created.CompanyId ??= brandOwner;

            return await modelRepository.AddAsync(created, cancellationToken);
        }

        public async Task<Brand> GetOrCreateGenericBrandAsync(CancellationToken cancellationToken)
        {
            var existing = await brandQueries.GetByTitleAsync(GenericBrandTitle, cancellationToken);
            if (existing.IsSome)
                return existing.Match(b => b, () => throw new InvalidOperationException());

            return await brandRepository.AddAsync(Brand.New(GenericBrandTitle), cancellationToken);
        }
    }
}
