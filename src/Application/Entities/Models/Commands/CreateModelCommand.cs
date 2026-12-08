using Application.Common;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Persistence;
using Application.Common.Interfaces.Repositories;
using Application.Entities.Models.Exceptions;
using Domain.Models.ToolInfo;
using LanguageExt;
using MediatR;

namespace Application.Entities.Models.Commands
{
    public record CreateModelCommand : IRequest<Either<ModelException, Model>>
    {
        public required string Title { get; init; }
        // Бренд і тип обовязкові: модель - єдина точка, звідки інструмент
        // дізнається свій тип і бренд.
        public required Guid BrandId { get; init; }
        public required Guid ToolTypeId { get; init; }
        // Підтип (електричний / бензиновий / ручний) — необов'язковий.
        public Guid? ToolSubtypeId { get; init; }
    }

    public class CreateModelCommandHandler(
        IModelQueries queries,
        IBrandQueries brandQueries,
        IToolTypeQueries toolTypeQueries,
        IModelRepository repository,
        ICurrentUser currentUser,
        ICurrentTenant currentTenant)
        : IRequestHandler<CreateModelCommand, Either<ModelException, Model>>
    {
        public async Task<Either<ModelException, Model>> Handle(
            CreateModelCommand request,
            CancellationToken cancellationToken)
        {
            var brandId = new BrandId(request.BrandId);
            var brand = await brandQueries.GetByIdAsync(brandId, cancellationToken);
            if (brand.IsNone)
                return new BrandNotFoundForModelException(brandId);

            var toolTypeId = new ToolTypeId(request.ToolTypeId);
            var toolType = await toolTypeQueries.GetByIdAsync(toolTypeId, cancellationToken);
            if (toolType.IsNone)
                return new ToolTypeNotFoundForModelException(toolTypeId);

            // Ключ моделі - (бренд, тип, назва): "gs-180" від різних брендів
            // це різні моделі, тому глобальна перевірка по назві більше не діє.
            var existing = await queries.GetByBrandTypeTitleAsync(
                brandId, toolTypeId, request.Title.Trim().ToLower(), cancellationToken);

            return await existing.MatchAsync(
                m => new ModelAlreadyExistsException(m.Id),
                () => CreateEntity(request, cancellationToken));
        }

        private async Task<Either<ModelException, Model>> CreateEntity(
            CreateModelCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var newModel = Model.New(
                    request.Title,
                    new BrandId(request.BrandId),
                    new ToolTypeId(request.ToolTypeId),
                    isGeneric: false,
                    toolSubtypeId: request.ToolSubtypeId.HasValue
                        ? new ToolSubtypeId(request.ToolSubtypeId.Value)
                        : null);
                newModel.CompanyId = currentUser.DictionaryOwner(currentTenant);
                var result = await repository.AddAsync(newModel, cancellationToken);
                return result;
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new ModelAlreadyExistsException(ModelId.Empty());
            }
            catch (Exception ex)
            {
                return new UnhandledModelException(ModelId.Empty(), ex);
            }
        }
    }
}