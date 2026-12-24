using Application.Common.Behaviours;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Evidence;
using Application.Common.Interfaces.Services;
using Domain.Models.Evidence;
using Application.Common.Interfaces.Repositories;
using Application.Entities.VehicleTransfers.Exceptions;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleTransfers.Commands
{
    public record AcceptVehicleTransferCommand : ICompanyOperation, IRequest<Either<VehicleTransferException, VehicleTransfer>>
    {
        public required Guid TransferId { get; init; }
        public required Guid ResponderUserId { get; init; }
        /// <summary>Докази дії; <c>null</c> — внутрішній виклик сервера.</summary>
        public ActionEvidenceInput? Evidence { get; init; }
    }

    public record RejectVehicleTransferCommand : ICompanyOperation, IRequest<Either<VehicleTransferException, VehicleTransfer>>
    {
        public required Guid TransferId { get; init; }
        public required Guid ResponderUserId { get; init; }
    }

    public record CancelVehicleTransferCommand : ICompanyOperation, IRequest<Either<VehicleTransferException, VehicleTransfer>>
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
        IApplicationDbContext dbContext,
        IVehicleCondition conditions,
        IActionEvidence evidence,
        ITransferNotifications notifications)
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

            var vehicleId = assignment.Match(a => a.VehicleId.Value, () => Guid.Empty);
            var condition = await conditions.OfAsync(vehicleId, cancellationToken);
            if (condition is { WrittenOff: true })
                return new VehicleWrittenOffException();
            if (request.Evidence is { } input)
            {
                var kinds = await evidence.VehiclePhotoKindsAsync(vehicleId, cancellationToken);
                if ((await evidence.CheckPhotoAsync(input, input.PhotoSessionId, kinds, cancellationToken)
                     ?? await evidence.CheckVehicleAsync(input, vehicleId, cancellationToken)) is { } refusal)
                    return new VehicleTransferEvidenceException(refusal);
            }

            using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
            try
            {
                var target = assignment.Match(a => a, () => throw new InvalidOperationException());
                target.Transfer(entity.ToUserId);
                await assignmentRepository.UpdateAsync(target, cancellationToken);

                entity.Accept();
                var result = await transferRepository.UpdateAsync(entity, cancellationToken);
                if (request.Evidence is { } proof)
                    await evidence.RecordAsync(new EvidenceRecord(proof, AttentionSubjects.VehicleTransfer,
                        entity.Id.Value, EvidenceActions.Accept, proof.PhotoSessionId), cancellationToken);
                if (condition is not null)
                    await conditions.ReportTakenAsync(vehicleId, condition, request.ResponderUserId,
                        AttentionSubjects.VehicleTransfer, entity.Id.Value, EvidenceActions.Accept, cancellationToken);

                transaction.Commit();
                await notifications.VehicleAsync(entity.Id.Value, cancellationToken);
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
        IVehicleTransferRepository repository,
        ITransferNotifications notifications)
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
                var result = await repository.UpdateAsync(entity, cancellationToken);
                await notifications.VehicleAsync(result.Id.Value, cancellationToken);
                return result;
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
