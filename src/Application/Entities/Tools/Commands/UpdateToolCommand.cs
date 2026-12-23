using Application.Common.Behaviours;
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
    public record UpdateToolCommand : ICompanyOperation, IRequest<Either<ToolException, Tool>>
    {
        public required Guid ToolId { get; init; }
        // Необовʼязковий: якщо не переданий — лишається тип поточної моделі.
        public Guid? ToolTypeId { get; init; }
        public Guid? BrandId { get; init; }
        public Guid? ModelId { get; init; }
        public string? SerialNumber { get; init; }
        /// <summary><c>null</c> — залишити поточну ціну.</summary>
        public decimal? Price { get; init; }
        /// <summary><c>null</c> — залишити поточний статус.</summary>
        public Guid? ToolStatusId { get; init; }
    }

    public class UpdateToolCommandHandler(
        IToolsQueries toolsQueries,
        IModelResolver modelResolver,
        IToolStatusQueries toolStatusQueries,
        IToolsRepository repository)
        : IRequestHandler<UpdateToolCommand, Either<ToolException, Tool>>
    {
        public async Task<Either<ToolException, Tool>> Handle(
            UpdateToolCommand request,
            CancellationToken cancellationToken)
        {
            var toolId = new ToolId(request.ToolId);

            var tool = await toolsQueries.GetByIdAsync(toolId, cancellationToken);
            if (tool.IsNone)
                return new ToolNotFoundException(toolId);

            var entity = tool.Match(t => t, () => throw new InvalidOperationException());

            // Статус, як і в окремій зміні статусу, має існувати в довіднику компанії.
            if (request.ToolStatusId is { } statusId)
            {
                var status = await toolStatusQueries.GetByIdAsync(new ToolStatusId(statusId), cancellationToken);
                if (status.IsNone)
                    return new ToolStatusNotFoundForToolException(new ToolStatusId(statusId));
                request = request with
                {
                    ToolStatusId = (await toolStatusQueries.StoredIdAsync(
                        status.MatchUnsafe(s => s, () => null)!, cancellationToken)).Value
                };
            }

            // Тип інструмента живе на моделі: беремо присланий або той, що вже є.
            var toolTypeId = request.ToolTypeId.HasValue
                ? new ToolTypeId(request.ToolTypeId.Value)
                : entity.Model?.ToolTypeId;

            if (toolTypeId is null)
                return new ToolTypeNotFoundForToolException(new ToolTypeId(Guid.Empty));

            var resolved = await modelResolver.ResolveAsync(
                toolTypeId,
                request.BrandId.HasValue ? new BrandId(request.BrandId.Value) : null,
                request.ModelId.HasValue ? new ModelId(request.ModelId.Value) : null,
                cancellationToken);

            return await resolved.MatchAsync(
                model => UpdateEntity(entity, model, request, cancellationToken),
                error => Task.FromResult<Either<ToolException, Tool>>(error.ToToolException()));
        }

        private async Task<Either<ToolException, Tool>> UpdateEntity(
            Tool entity,
            Model model,
            UpdateToolCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                entity.Update(model.Id, request.SerialNumber, request.Price ?? entity.Price);
                if (request.ToolStatusId is { } statusId)
                    entity.ChangeStatus(new ToolStatusId(statusId));
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledToolException(entity.Id, ex);
            }
        }
    }
}
