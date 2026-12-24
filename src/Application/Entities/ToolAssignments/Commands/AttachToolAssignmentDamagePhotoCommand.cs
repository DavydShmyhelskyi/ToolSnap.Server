using Application.Common.Behaviours;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Services;
using Application.Common.Interfaces.Repositories;
using Application.Entities.ToolAssignments.Exceptions;
using Domain.Models.Files;
using Domain.Models.ToolAssignments;
using LanguageExt;
using MediatR;

namespace Application.Entities.ToolAssignments.Commands
{
    /// <summary>
    /// Додає фото пошкодження до повернення, позначеного як пошкоджене.
    /// Фото надсилається окремим запитом після самого повернення.
    /// </summary>
    public record AttachToolAssignmentDamagePhotoCommand
        : ICompanyOperation, IRequest<Either<ToolAssignmentException, ToolAssignment>>
    {
        public required Guid ToolAssignmentId { get; init; }
        public required string OriginalName { get; init; }
        public string? ContentType { get; init; }
        public required Stream FileStream { get; init; }
    }

    public class AttachToolAssignmentDamagePhotoCommandHandler(
        IToolAssignmentQueries toolAssignmentQueries,
        IToolAssignmentsRepository repository,
        IStoredFileRepository fileRepository,
        IFileStorage fileStorage,
        IDamageReports reports)
        : IRequestHandler<AttachToolAssignmentDamagePhotoCommand, Either<ToolAssignmentException, ToolAssignment>>
    {
        public async Task<Either<ToolAssignmentException, ToolAssignment>> Handle(
            AttachToolAssignmentDamagePhotoCommand request,
            CancellationToken cancellationToken)
        {
            var id = new ToolAssignmentId(request.ToolAssignmentId);
            var assignment = await toolAssignmentQueries.GetByIdAsync(id, cancellationToken);

            return await assignment.MatchAsync(
                entity => Attach(entity, request, cancellationToken),
                () => new ToolAssignmentNotFoundException(id));
        }

        private async Task<Either<ToolAssignmentException, ToolAssignment>> Attach(
            ToolAssignment entity,
            AttachToolAssignmentDamagePhotoCommand request,
            CancellationToken cancellationToken)
        {
            // Фото має сенс лише для повернення, оформленого як пошкоджене.
            if (!entity.IsDamaged)
                return new ToolAssignmentNotDamagedException(entity.Id);
            // Фото, за яким уже вирішили, хто платить, замінити не можна.
            if (entity.DamagePhotoFileId is not null && await reports.IsDecidedAsync(entity.Id.Value, cancellationToken))
                return new PhotosLockedException(entity.Id);

            try
            {
                var file = StoredFile.New(
                    ToolAssignment.DamageStoragePrefix(entity.Id),
                    request.OriginalName,
                    request.ContentType,
                    request.FileStream.CanSeek ? request.FileStream.Length : 0);

                await fileRepository.AddAsync(file, cancellationToken);
                await fileStorage.UploadAsync(request.FileStream, file.StorageKey, cancellationToken);

                entity.AttachDamagePhoto(file.Id);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledToolAssignmentException(entity.Id, ex);
            }
        }
    }
}
