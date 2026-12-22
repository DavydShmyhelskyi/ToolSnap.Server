using Application.Common.Availability;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Entities.Tools.Exceptions;
using Domain.Models.Tools;
using Domain.Models.ToolInfo;
using LanguageExt;
using MediatR;

namespace Application.Entities.Tools.Commands
{
    public record CreateToolCommand : IRequest<Either<ToolException, Tool>>
    {
        // Контракт API не змінився: клієнт і далі присилає тип/бренд/модель.
        // Тип і бренд більше не зберігаються на інструменті — вони резолвляться
        // в ModelId (IModelResolver), бо в БД їх несе тільки модель.
        public required Guid ToolTypeId { get; init; }
        public Guid? BrandId { get; init; }
        public Guid? ModelId { get; init; }
        public required Guid ToolStatusId { get; init; }
        public string? SerialNumber { get; init; }
        public decimal Price { get; init; } = 0;
    }

    public class CreateToolCommandHandler(
        IToolsRepository repository,
        IModelResolver modelResolver,
        IToolStatusQueries toolStatusQueries)
        : IRequestHandler<CreateToolCommand, Either<ToolException, Tool>>
    {
        public async Task<Either<ToolException, Tool>> Handle(
            CreateToolCommand request,
            CancellationToken cancellationToken)
        {
            var toolStatusId = new ToolStatusId(request.ToolStatusId);

            var toolStatus = await toolStatusQueries.GetByIdAsync(toolStatusId, cancellationToken);
            if (toolStatus.IsNone)
                return new ToolStatusNotFoundForToolException(toolStatusId);
            toolStatusId = await toolStatusQueries.StoredIdAsync(
                toolStatus.MatchUnsafe(s => s, () => null)!, cancellationToken);

            var resolved = await modelResolver.ResolveAsync(
                new ToolTypeId(request.ToolTypeId),
                request.BrandId.HasValue ? new BrandId(request.BrandId.Value) : null,
                request.ModelId.HasValue ? new ModelId(request.ModelId.Value) : null,
                cancellationToken);

            return await resolved.MatchAsync(
                model => CreateEntity(model, request, toolStatusId, cancellationToken),
                error => Task.FromResult<Either<ToolException, Tool>>(error.ToToolException()));
        }

        private async Task<Either<ToolException, Tool>> CreateEntity(
            Model model,
            CreateToolCommand request,
            ToolStatusId toolStatusId,
            CancellationToken cancellationToken)
        {
            try
            {
                var newTool = Tool.New(
                    model.Id,
                    toolStatusId,
                    request.SerialNumber,
                    request.Price);

                return await repository.AddAsync(newTool, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledToolException(ToolId.Empty(), ex);
            }
        }
    }

    public static class ModelResolutionErrorExtensions
    {
        public static ToolException ToToolException(this ModelResolutionError error)
            => error.Kind switch
            {
                ModelResolutionErrorKind.ToolTypeNotFound
                    => new ToolTypeNotFoundForToolException(new ToolTypeId(error.Id)),
                ModelResolutionErrorKind.BrandNotFound
                    => new BrandNotFoundForToolException(new BrandId(error.Id)),
                ModelResolutionErrorKind.ModelNotFound
                    => new ModelNotFoundForToolException(new ModelId(error.Id)),
                ModelResolutionErrorKind.ModelTypeMismatch
                    => new ModelTypeMismatchForToolException(new ModelId(error.Id)),
                _ => new ModelBrandMismatchForToolException(new ModelId(error.Id))
            };
    }
}
