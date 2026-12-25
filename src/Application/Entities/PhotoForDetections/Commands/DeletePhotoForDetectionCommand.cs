using Application.Common.Behaviours;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.PhotoForDetections.Exceptions;
using Domain.Models.PhotoSessions;
using LanguageExt;
using MediatR;

namespace Application.Entities.PhotoForDetections.Commands
{
    public record DeletePhotoForDetectionCommand : ICompanyOperation, IRequest<Either<PhotoForDetectionException, PhotoForDetection>>
    {
        public required Guid PhotoForDetectionId { get; init; }
    }

    public class DeletePhotoForDetectionCommandHandler(
    IPhotoForDetectionQueries queries,
    IPhotoSessionsQueries sessions,
    IPhotoForDetectionRepository repository,
    IStoredFileRepository fileRepository,
    IFileStorage fileStorage)
    : IRequestHandler<DeletePhotoForDetectionCommand, Either<PhotoForDetectionException, PhotoForDetection>>
    {
        public async Task<Either<PhotoForDetectionException, PhotoForDetection>> Handle(
            DeletePhotoForDetectionCommand request,
            CancellationToken cancellationToken)
        {
            var id = new PhotoForDetectionId(request.PhotoForDetectionId);
            var entityOption = await queries.GetByIdAsync(id, cancellationToken);

            return await entityOption.MatchAsync(
                async entity =>
                {
                    // Фото, за яким уже є дія чи репорт, — доказ, зокрема для боргу: його не стирає й адміністратор.
                    var session = await sessions.GetByIdAsync(entity.PhotoSessionId, cancellationToken);
                    if (session.Exists(s => s.UsedAt is not null))
                        return new PhotosLockedException();

                    try
                    {
                        // 1️⃣ Спочатку видаляємо файл
                        if (entity.File is not null)
                            await fileStorage.DeleteAsync(entity.File.StorageKey, cancellationToken);

                        // 2️⃣ Потім запис у БД
                        await repository.DeleteAsync(entity, cancellationToken);

                        if (entity.File is not null)
                            await fileRepository.DeleteAsync(entity.File, cancellationToken);

                        return entity;
                    }
                    catch (Exception ex)
                    {
                        return new UnhandledPhotoForDetectionException(id, ex);
                    }
                },
                () => Task.FromResult<Either<PhotoForDetectionException, PhotoForDetection>>(
                    new PhotoForDetectionNotFoundException(id))
            );
        }
    }
}