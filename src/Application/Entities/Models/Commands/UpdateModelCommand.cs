using Application.Common.Interfaces.Queries;
using Application.Common.Persistence;
using Application.Common.Interfaces.Repositories;
using Application.Entities.Models.Exceptions;
using Domain.Models.ToolInfo;
using LanguageExt;
using MediatR;

namespace Application.Entities.Models.Commands
{
    public record UpdateModelCommand : IRequest<Either<ModelException, Model>>
    {
        public required Guid ModelId { get; init; }
        public required string Title { get; init; }
        public required Guid BrandId { get; init; }
        public required Guid ToolTypeId { get; init; }
        // Підтип (електричний / бензиновий / ручний) — необов'язковий.
        public Guid? ToolSubtypeId { get; init; }
    }

    public class UpdateModelCommandHandler(
        IModelQueries queries,
        IBrandQueries brandQueries,
        IToolTypeQueries toolTypeQueries,
        IModelRepository repository)
        : IRequestHandler<UpdateModelCommand, Either<ModelException, Model>>
    {
        public async Task<Either<ModelException, Model>> Handle(
            UpdateModelCommand request,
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

            var id = new ModelId(request.ModelId);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                m => UpdateEntity(m, request, cancellationToken),
                () => new ModelNotFoundException(id));
        }

        private async Task<Either<ModelException, Model>> UpdateEntity(
            Model entity,
            UpdateModelCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                entity.Update(
                    request.Title,
                    new BrandId(request.BrandId),
                    new ToolTypeId(request.ToolTypeId),
                    request.ToolSubtypeId.HasValue
                        ? new ToolSubtypeId(request.ToolSubtypeId.Value)
                        : null);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new ModelAlreadyExistsException(entity.Id);
            }
            catch (Exception ex)
            {
                return new UnhandledModelException(entity.Id, ex);
            }
        }
    }
}