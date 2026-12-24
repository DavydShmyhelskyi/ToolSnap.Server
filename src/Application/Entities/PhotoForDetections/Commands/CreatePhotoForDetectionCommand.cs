using Application.Common.Behaviours;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.PhotoForDetections.Exceptions;
using Domain.Models.Files;
using Domain.Models.PhotoSessions;
using LanguageExt;
using MediatR;

namespace Application.Entities.PhotoForDetections.Commands
{
    public record CreatePhotoForDetectionCommand
    : ICompanyOperation, IRequest<Either<PhotoForDetectionException, PhotoForDetection>>
    {
        public required Guid PhotoSessionId { get; init; }
        public required string OriginalName { get; init; }
        public string? ContentType { get; init; }
        public required Stream FileStream { get; init; }
        public string? Kind { get; init; }
    }

    public class CreatePhotoForDetectionCommandHandler(
    IPhotoForDetectionRepository repository,
    IStoredFileRepository fileRepository,
    IPhotoSessionsQueries photoSessionQueries,
    IPhotoForDetectionQueries photoQueries,
    IFileStorage fileStorage)
    : IRequestHandler<CreatePhotoForDetectionCommand, Either<PhotoForDetectionException, PhotoForDetection>>
    {
        public const int MaxPhotosPerSession = 20;

        /// <summary>Телефон стискає фото до сотень кілобайтів, тож справжня сесія й близько стільки не займає.</summary>
        public const long MaxBytesPerSession = 40 * 1024 * 1024;

        public async Task<Either<PhotoForDetectionException, PhotoForDetection>> Handle(
            CreatePhotoForDetectionCommand request,
            CancellationToken cancellationToken)
        {
            var photoSessionId = new PhotoSessionId(request.PhotoSessionId);

            var photoSession = await photoSessionQueries.GetByIdAsync(photoSessionId, cancellationToken);
            if (photoSession.IsNone)
                return new PhotoSessionNotFoundForPhotoException(photoSessionId);

            // За фото вже видано чи повернуто: докази після цього не доповнюють.
            if (photoSession.Match(s => s.UsedAt is not null, () => false))
                return new PhotosLockedException();

            // Усі фото сесії разом читаються в пам'ять і йдуть до ШІ.
            var photos = await photoQueries.GetByPhotoSessionIdAsync(photoSessionId, cancellationToken);
            if (photos.Count >= MaxPhotosPerSession
                || photos.Sum(p => p.File?.SizeBytes ?? 0) + request.FileStream.Length > MaxBytesPerSession)
                return new TooManySessionPhotosException();

            return await CreateAndUpload(request, photoSessionId, cancellationToken);
        }

        private async Task<Either<PhotoForDetectionException, PhotoForDetection>> CreateAndUpload(
            CreatePhotoForDetectionCommand request,
            PhotoSessionId photoSessionId,
            CancellationToken cancellationToken)
        {
            PhotoForDetection? entity = null;

            try
            {
                // Метадані файлу - у files; звідти й шлях у сховищі.
                var file = StoredFile.New(
                    PhotoForDetection.StoragePrefix(photoSessionId),
                    request.OriginalName,
                    request.ContentType,
                    request.FileStream.CanSeek ? request.FileStream.Length : 0);

                await fileRepository.AddAsync(file, cancellationToken);

                entity = PhotoForDetection.New(photoSessionId, file.Id);
                entity.Kind = string.IsNullOrWhiteSpace(request.Kind) ? null : request.Kind.Trim().ToLowerInvariant();

                // 1?? Спочатку upload
                await fileStorage.UploadAsync(
                    request.FileStream,
                    file.StorageKey,
                    cancellationToken);

                // 2?? Потім збереження в БД
                await repository.AddAsync(entity, cancellationToken);

                return entity;
            }
            catch (Exception ex)
            {
                return new UnhandledPhotoForDetectionException(
                    entity?.Id ?? PhotoForDetectionId.Empty(), ex);
            }
        }
    }
}