using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Entities.DetectedTools.Exceptions;
using Domain.Models.PhotoSessions;
using Domain.Models.DetectedTools;
using Domain.Models.ToolInfo;
using LanguageExt;
using MediatR;

namespace Application.Entities.DetectedTools.Commands
{
    public record CreateDetectedToolCommand : IRequest<Either<DetectedToolException, DetectedTool>>
    {
        public required Guid PhotoSessionId { get; init; }
        public required Guid ToolTypeId { get; init; }
        public Guid? BrandId { get; init; }
        public Guid? ModelId { get; init; }

        // Сирі рядки від Gemini до резолву — зберігаються як текст (у БД немає
        // FK на tool_types/brands з детекції: це дублювало б шлях через models).
        public string? TypeText { get; init; }
        public string? BrandText { get; init; }
        public string? ModelText { get; init; }

        public string? SerialNumber { get; init; }
        public required float Confidence { get; init; }
        public required bool RedFlagged { get; init; }
    }

    public class CreateDetectedToolCommandHandler(
        IDetectedToolRepository repository,
        IPhotoSessionsQueries photoSessionQueries,
        IModelResolver modelResolver)
        : IRequestHandler<CreateDetectedToolCommand, Either<DetectedToolException, DetectedTool>>
    {
        public async Task<Either<DetectedToolException, DetectedTool>> Handle(
            CreateDetectedToolCommand request,
            CancellationToken cancellationToken)
        {
            var photoSessionId = new PhotoSessionId(request.PhotoSessionId);

            var photoSession = await photoSessionQueries.GetByIdAsync(photoSessionId, cancellationToken);
            if (photoSession.IsNone)
                return new PhotoSessionNotFoundForDetectedToolException(photoSessionId);

            // Тип/бренд/модель зводяться до однієї моделі: нерозпізнана модель
            // потрапляє на узагальнену модель типу (Model.IsGeneric).
            var resolved = await modelResolver.ResolveAsync(
                new ToolTypeId(request.ToolTypeId),
                request.BrandId.HasValue ? new BrandId(request.BrandId.Value) : null,
                request.ModelId.HasValue ? new ModelId(request.ModelId.Value) : null,
                cancellationToken);

            return await resolved.MatchAsync(
                model => CreateEntity(model, request, photoSessionId, cancellationToken),
                error => Task.FromResult<Either<DetectedToolException, DetectedTool>>(
                    error.ToDetectedToolException()));
        }

        private async Task<Either<DetectedToolException, DetectedTool>> CreateEntity(
            Model model,
            CreateDetectedToolCommand request,
            PhotoSessionId photoSessionId,
            CancellationToken cancellationToken)
        {
            try
            {
                var newDetectedTool = DetectedTool.New(
                    photoSessionId,
                    model.Id,
                    request.TypeText,
                    request.BrandText,
                    request.ModelText,
                    request.SerialNumber,
                    request.Confidence,
                    request.RedFlagged);

                return await repository.AddAsync(newDetectedTool, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledDetectedToolException(DetectedToolId.Empty(), ex);
            }
        }
    }

    public static class DetectedToolModelResolutionExtensions
    {
        public static DetectedToolException ToDetectedToolException(this ModelResolutionError error)
            => error.Kind switch
            {
                ModelResolutionErrorKind.ToolTypeNotFound
                    => new ToolTypeNotFoundForDetectedToolException(new ToolTypeId(error.Id)),
                ModelResolutionErrorKind.BrandNotFound
                    => new BrandNotFoundForDetectedToolException(new BrandId(error.Id)),
                ModelResolutionErrorKind.ModelNotFound
                    => new ModelNotFoundForDetectedToolException(new ModelId(error.Id)),
                _ => new ModelMismatchForDetectedToolException(new ModelId(error.Id))
            };
    }
}
