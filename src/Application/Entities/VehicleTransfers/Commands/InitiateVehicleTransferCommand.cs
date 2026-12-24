using Application.Common.Behaviours;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Entities.VehicleTransfers.Exceptions;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleTransfers.Commands
{
    /// <summary>
    /// Водій передає техніку іншому водію. Техніка визначається активним
    /// закріпленням, тому власного vehicle_id передача не зберігає.
    /// </summary>
    public record InitiateVehicleTransferCommand : ICompanyOperation, IRequest<Either<VehicleTransferException, VehicleTransfer>>
    {
        public required Guid VehicleId { get; init; }
        public required Guid FromUserId { get; init; }
        public required Guid ToUserId { get; init; }
    }

    public class InitiateVehicleTransferCommandHandler(
        IVehicleOperationQueries operationQueries,
        IVehicleCondition conditions,
        IVehicleTransferRepository repository,
        IUsersQueries usersQueries,
        ITransferNotifications notifications)
        : IRequestHandler<InitiateVehicleTransferCommand, Either<VehicleTransferException, VehicleTransfer>>
    {
        public async Task<Either<VehicleTransferException, VehicleTransfer>> Handle(
            InitiateVehicleTransferCommand request,
            CancellationToken cancellationToken)
        {
            var toUserId = new UserId(request.ToUserId);
            if (!(await usersQueries.GetByIdAsync(toUserId, cancellationToken)).Match(u => u.IsActive, () => false))
                return new UserNotFoundForTransferException(toUserId);

            var vehicleId = new VehicleId(request.VehicleId);
            var fromUserId = new UserId(request.FromUserId);

            var active = await operationQueries.GetActiveAssignmentAsync(vehicleId, cancellationToken);
            if (active.IsNone)
                return new VehicleNotAssignedToUserException(vehicleId, fromUserId);

            var assignment = active.Match(a => a, () => throw new InvalidOperationException());
            if (assignment.UserId != fromUserId)
                return new VehicleNotAssignedToUserException(vehicleId, fromUserId);

            if (await conditions.OfAsync(request.VehicleId, cancellationToken) is { WrittenOff: true })
                return new VehicleWrittenOffException();

            var pending = await operationQueries.GetPendingTransferAsync(assignment.Id, cancellationToken);
            if (pending.IsSome)
                return new VehicleTransferAlreadyPendingException(vehicleId);

            try
            {
                var transfer = VehicleTransfer.New(assignment.Id, fromUserId, toUserId);
                var added = await repository.AddAsync(transfer, cancellationToken);
                await notifications.VehicleAsync(added.Id.Value, cancellationToken);
                return added;
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleTransferException(VehicleTransferId.Empty(), ex);
            }
        }
    }
}
