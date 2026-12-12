using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.VehicleTransfers.Exceptions;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleTransfers.Commands
{
    public record AcceptVehicleTransferCommand : IRequest<Either<VehicleTransferException, VehicleTransfer>>
    {
        public required Guid TransferId { get; init; }
        public required Guid ResponderUserId { get; init; }
    }

    public record RejectVehicleTransferCommand : IRequest<Either<VehicleTransferException, VehicleTransfer>>
    {
        public required Guid TransferId { get; init; }
        public required Guid ResponderUserId { get; init; }
    }

    public record CancelVehicleTransferCommand : IRequest<Either<VehicleTransferException, VehicleTransfer>>
    {
        public required Guid TransferId { get; init; }
        public required Guid InitiatorUserId { get; init; }
    }

    /// <summary>
    /// Прийняття передачі переписує водія на закріпленні - інших наслідків
    /// немає: історія лишається в самій передачі.
    /// </summary>
    public class AcceptVehicleTransferCommandHandler(
        IVehicleOperationQueries operationQueries,
        IVehicleTransferRepository transferRepository,
        IVehicleAssignmentRepository assignmentRepository,
        IApplicationDbContext dbContext)
        : IRequestHandler<AcceptVehicleTransferCommand, Either<VehicleTransferException, VehicleTransfer>>
    {
        public async Task<Either<VehicleTransferException, VehicleTransfer>> Handle(
            AcceptVehicleTransferCommand request,
            CancellationToken cancellationToken)
        {
            var transferId = new VehicleTransferId(request.TransferId);
            var transfer = await operationQueries.GetTransferByIdAsync(transferId, cancellationToken);
            if (transfer.IsNone)
                return new VehicleTransferNotFoundException(transferId);

            var entity = transfer.Match(t => t, () => throw new InvalidOperationException());

            if (entity.Status != VehicleTransferStatus.Pending)
                return new VehicleTransferNotPendingException(transferId);

            if (entity.ToUserId != new UserId(request.ResponderUserId))
                return new VehicleTransferUnauthorizedException(transferId);

            var assignment = await operationQueries.GetAssignmentByIdAsync(
                entity.VehicleAssignmentId, cancellationToken);

            if (assignment.IsNone)
                return new VehicleTransferNotFoundException(transferId);

            if (assignment.Exists(a => a.ReturnedAt is not null))
                return new VehicleTransferAssignmentClosedException(transferId);

            using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
            try
            {
                var target = assignment.Match(a => a, () => throw new InvalidOperationException());
                target.Transfer(entity.ToUserId);
                await assignmentRepository.UpdateAsync(target, cancellationToken);

                entity.Accept();
                var result = await transferRepository.UpdateAsync(entity, cancellationToken);

                transaction.Commit();
                return result;
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return new UnhandledVehicleTransferException(transferId, ex);
            }
        }
    }

    public class RejectVehicleTransferCommandHandler(
        IVehicleOperationQueries operationQueries,
        IVehicleTransferRepository repository)
        : IRequestHandler<RejectVehicleTransferCommand, Either<VehicleTransferException, VehicleTransfer>>
    {
        public async Task<Either<VehicleTransferException, VehicleTransfer>> Handle(
            RejectVehicleTransferCommand request,
            CancellationToken cancellationToken)
        {
            var transferId = new VehicleTransferId(request.TransferId);
            var transfer = await operationQueries.GetTransferByIdAsync(transferId, cancellationToken);
            if (transfer.IsNone)
                return new VehicleTransferNotFoundException(transferId);

            var entity = transfer.Match(t => t, () => throw new InvalidOperationException());

            if (entity.Status != VehicleTransferStatus.Pending)
                return new VehicleTransferNotPendingException(transferId);

            if (entity.ToUserId != new UserId(request.ResponderUserId))
                return new VehicleTransferUnauthorizedException(transferId);

            try
            {
                entity.Reject();
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleTransferException(transferId, ex);
            }
        }
    }

    public class CancelVehicleTransferCommandHandler(
        IVehicleOperationQueries operationQueries,
        IVehicleTransferRepository repository)
        : IRequestHandler<CancelVehicleTransferCommand, Either<VehicleTransferException, VehicleTransfer>>
    {
        public async Task<Either<VehicleTransferException, VehicleTransfer>> Handle(
            CancelVehicleTransferCommand request,
            CancellationToken cancellationToken)
        {
            var transferId = new VehicleTransferId(request.TransferId);
            var transfer = await operationQueries.GetTransferByIdAsync(transferId, cancellationToken);
            if (transfer.IsNone)
                return new VehicleTransferNotFoundException(transferId);

            var entity = transfer.Match(t => t, () => throw new InvalidOperationException());

            if (entity.Status != VehicleTransferStatus.Pending)
                return new VehicleTransferNotPendingException(transferId);

            // Скасувати може лише той, хто ініціював.
            if (entity.FromUserId != new UserId(request.InitiatorUserId))
                return new VehicleTransferUnauthorizedException(transferId);

            try
            {
                entity.Cancel();
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleTransferException(transferId, ex);
            }
        }
    }
}
