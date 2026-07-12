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
        public Guid? BrandId { get; init; }
    }

    public class CreateModelCommandHandler(
        IModelQueries queries,
        IBrandQueries brandQueries,
        IModelRepository repository)
        : IRequestHandler<CreateModelCommand, Either<ModelException, Model>>
    {
        public async Task<Either<ModelException, Model>> Handle(
            CreateModelCommand request,
            CancellationToken cancellationToken)
        {
            if (request.BrandId.HasValue)
            {
                var brandId = new BrandId(request.BrandId.Value);
                var brand = await brandQueries.GetByIdAsync(brandId, cancellationToken);
                if (brand.IsNone)
                    return new BrandNotFoundForModelException(brandId);
            }

            var existing = await queries.GetByTitleAsync(request.Title, cancellationToken);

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
                var brandId = request.BrandId.HasValue ? new BrandId(request.BrandId.Value) : null;
                var newModel = Model.New(request.Title, brandId);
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