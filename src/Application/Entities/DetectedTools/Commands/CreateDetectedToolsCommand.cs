using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Entities.DetectedTools.Exceptions;
using Domain.Models.DetectedTools;
using Domain.Models.PhotoSessions;
using Domain.Models.ToolInfo;
using LanguageExt;
using MediatR;
using static LanguageExt.Prelude;

namespace Application.Entities.DetectedTools.Commands
{
    public record CreateDetectedToolsCommandItem
    {
        public required Guid PhotoSessionId { get; init; }
        public required Guid ToolTypeId { get; init; }
        public Guid? BrandId { get; init; }
        public Guid? ModelId { get; init; }
        public string? TypeText { get; init; }
        public string? BrandText { get; init; }
        public string? ModelText { get; init; }
        public string? SerialNumber { get; init; }
        public required float Confidence { get; init; }
        public required bool RedFlagged { get; init; }
    }

    public record CreateDetectedToolsCommand
        : IRequest<Either<DetectedToolException, IReadOnlyList<DetectedTool>>>
    {
        public required IReadOnlyList<CreateDetectedToolsCommandItem> Items { get; init; }
    }

    public class CreateDetectedToolsCommandHandler(
        IDetectedToolRepository repository,
        IPhotoSessionsQueries photoSessionQueries,
        IModelResolver modelResolver)
        : IRequestHandler<CreateDetectedToolsCommand, Either<DetectedToolException, IReadOnlyList<DetectedTool>>>
    {
        public async Task<Either<DetectedToolException, IReadOnlyList<DetectedTool>>> Handle(
            CreateDetectedToolsCommand request,
            CancellationToken cancellationToken)
        {
            var created = new List<DetectedTool>(request.Items.Count);

            try
            {
                foreach (var item in request.Items)
                {
                    var photoSessionId = new PhotoSessionId(item.PhotoSessionId);

                    var photoSession = await photoSessionQueries.GetByIdAsync(photoSessionId, cancellationToken);
                    if (photoSession.IsNone)
                        return new PhotoSessionNotFoundForDetectedToolException(photoSessionId);

                    var resolved = await modelResolver.ResolveAsync(
                        new ToolTypeId(item.ToolTypeId),
                        item.BrandId.HasValue ? new BrandId(item.BrandId.Value) : null,
                        item.ModelId.HasValue ? new ModelId(item.ModelId.Value) : null,
                        cancellationToken);

                    if (resolved.IsLeft)
                        return resolved.LeftToSeq().First().ToDetectedToolException();

                    var model = resolved.RightToSeq().First();

                    created.Add(DetectedTool.New(
                        photoSessionId,
                        model.Id,
                        item.TypeText,
                        item.BrandText,
                        item.ModelText,
                        item.SerialNumber,
                        item.Confidence,
                        item.RedFlagged));
                }

                var result = await repository.AddRangeAsync(created, cancellationToken);
                return Right<DetectedToolException, IReadOnlyList<DetectedTool>>(result);
            }
            catch (Exception ex)
            {
                return new UnhandledDetectedToolException(DetectedToolId.Empty(), ex);
            }
        }
    }
}
