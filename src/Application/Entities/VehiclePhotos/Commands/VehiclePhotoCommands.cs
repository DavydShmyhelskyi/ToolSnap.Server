using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.VehiclePhotos.Exceptions;
using Domain.Models.Files;
using Domain.Models.ToolPhotos;
using Domain.Models.Vehicles;
using FluentValidation;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehiclePhotos.Commands
{
    /// <summary>
    /// Фото техніки. Саме воно показується у пошуку за номером: водій вписує
    /// цифри й обирає авто, тицьнувши на фото.
    /// </summary>
    public record CreateVehiclePhotoCommand : IRequest<Either<VehiclePhotoException, VehiclePhoto>>
    {
        public required Guid VehicleId { get; init; }
        public required Guid PhotoTypeId { get; init; }
        public required string OriginalName { get; init; }
        public string? ContentType { get; init; }
        public required Stream FileStream { get; init; }
    }

    public record DeleteVehiclePhotoCommand : IRequest<Either<VehiclePhotoException, VehiclePhoto>>
    {
        public required Guid Id { get; init; }
    }

    public class CreateVehiclePhotoCommandHandler(
        IVehiclePhotoRepository repository,
        IStoredFileRepository fileRepository,
        IVehicleQueries vehicleQueries,
        IPhotoTypeQueries photoTypeQueries,
        IFileStorage fileStorage)
        : IRequestHandler<CreateVehiclePhotoCommand, Either<VehiclePhotoException, VehiclePhoto>>
    {
        public async Task<Either<VehiclePhotoException, VehiclePhoto>> Handle(
            CreateVehiclePhotoCommand request,
            CancellationToken cancellationToken)
        {
            var vehicleId = new VehicleId(request.VehicleId);
            if ((await vehicleQueries.GetByIdAsync(vehicleId, cancellationToken)).IsNone)
                return new VehicleNotFoundForPhotoException(vehicleId);

            var photoTypeId = new PhotoTypeId(request.PhotoTypeId);
            if ((await photoTypeQueries.GetByIdAsync(photoTypeId, cancellationToken)).IsNone)
                return new PhotoTypeNotFoundForVehiclePhotoException(photoTypeId);

            try
            {
                var file = StoredFile.New(
                    VehiclePhoto.StoragePrefix(vehicleId),
                    request.OriginalName,
                    request.ContentType,
                    request.FileStream.CanSeek ? request.FileStream.Length : 0);

                await fileRepository.AddAsync(file, cancellationToken);
                await fileStorage.UploadAsync(request.FileStream, file.StorageKey, cancellationToken);

                var photo = VehiclePhoto.New(vehicleId, photoTypeId, file.Id);
                return await repository.AddAsync(photo, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledVehiclePhotoException(VehiclePhotoId.Empty(), ex);
            }
        }
    }

    public class DeleteVehiclePhotoCommandHandler(
        IVehiclePhotoQueries queries,
        IVehiclePhotoRepository repository,
        IStoredFileRepository fileRepository,
        IFileStorage fileStorage)
        : IRequestHandler<DeleteVehiclePhotoCommand, Either<VehiclePhotoException, VehiclePhoto>>
    {
        public async Task<Either<VehiclePhotoException, VehiclePhoto>> Handle(
            DeleteVehiclePhotoCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehiclePhotoId(request.Id);
            var photo = await queries.GetByIdAsync(id, cancellationToken);

            return await photo.MatchAsync(
                entity => DeleteEntity(entity, cancellationToken),
                () => new VehiclePhotoNotFoundException(id));
        }

        private async Task<Either<VehiclePhotoException, VehiclePhoto>> DeleteEntity(
            VehiclePhoto entity,
            CancellationToken cancellationToken)
        {
            try
            {
                if (entity.File is not null)
                    await fileStorage.DeleteAsync(entity.File.StorageKey, cancellationToken);

                await repository.DeleteAsync(entity, cancellationToken);

                if (entity.File is not null)
                    await fileRepository.DeleteAsync(entity.File, cancellationToken);

                return entity;
            }
            catch (Exception ex)
            {
                return new UnhandledVehiclePhotoException(entity.Id, ex);
            }
        }
    }

    public class CreateVehiclePhotoCommandValidator : AbstractValidator<CreateVehiclePhotoCommand>
    {
        public CreateVehiclePhotoCommandValidator()
        {
            RuleFor(x => x.VehicleId).NotEmpty();
            RuleFor(x => x.PhotoTypeId).NotEmpty();
            RuleFor(x => x.OriginalName).NotEmpty();
        }
    }

    public class DeleteVehiclePhotoCommandValidator : AbstractValidator<DeleteVehiclePhotoCommand>
    {
        public DeleteVehiclePhotoCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
