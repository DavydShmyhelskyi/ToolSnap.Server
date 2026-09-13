using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.FuelLogs.Exceptions;
using Domain.Models.Files;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.FuelLogs.Commands
{
    /// <summary>
    /// Водій вносить заправку разом із фото чека. Запис створюється у статусі
    /// Pending: до підтвердження адміністратором він не рахується у витрати.
    /// </summary>
    public record CreateFuelLogCommand : IRequest<Either<FuelLogException, FuelLog>>
    {
        public required Guid VehicleId { get; init; }
        public required Guid UserId { get; init; }
        public required FuelKind FuelKind { get; init; }
        public required decimal Liters { get; init; }
        public required decimal Amount { get; init; }
        public int? UsageAtEvent { get; init; }
        public DateTime? FueledAt { get; init; }
        public string? Note { get; init; }

        // Фото чека або квитанції.
        public required string OriginalName { get; init; }
        public string? ContentType { get; init; }
        public required Stream FileStream { get; init; }
    }

    public class CreateFuelLogCommandHandler(
        IFuelLogRepository repository,
        IStoredFileRepository fileRepository,
        IVehicleQueries vehicleQueries,
        IUsersQueries usersQueries,
        IFileStorage fileStorage)
        : IRequestHandler<CreateFuelLogCommand, Either<FuelLogException, FuelLog>>
    {
        public async Task<Either<FuelLogException, FuelLog>> Handle(
            CreateFuelLogCommand request,
            CancellationToken cancellationToken)
        {
            var vehicleId = new VehicleId(request.VehicleId);
            if ((await vehicleQueries.GetByIdAsync(vehicleId, cancellationToken)).IsNone)
                return new VehicleNotFoundForFuelLogException(vehicleId);

            var userId = new UserId(request.UserId);
            if ((await usersQueries.GetByIdAsync(userId, cancellationToken)).IsNone)
                return new UserNotFoundForFuelLogException(userId);

            if (string.IsNullOrWhiteSpace(request.OriginalName))
                return new ReceiptRequiredException();

            try
            {
                // Метадані чека - у files, як і всі інші завантаження.
                var file = StoredFile.New(
                    $"fuel-receipts/{vehicleId.Value}",
                    request.OriginalName,
                    request.ContentType,
                    request.FileStream.CanSeek ? request.FileStream.Length : 0);

                await fileRepository.AddAsync(file, cancellationToken);
                await fileStorage.UploadAsync(request.FileStream, file.StorageKey, cancellationToken);

                var log = FuelLog.New(
                    vehicleId,
                    userId,
                    request.FuelKind,
                    request.Liters,
                    request.Amount,
                    file.Id,
                    request.FueledAt ?? DateTime.UtcNow,
                    request.UsageAtEvent,
                    request.Note);

                return await repository.AddAsync(log, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledFuelLogException(FuelLogId.Empty(), ex);
            }
        }
    }
}
