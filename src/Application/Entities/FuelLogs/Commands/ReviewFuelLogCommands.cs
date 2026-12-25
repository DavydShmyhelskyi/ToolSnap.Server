using Application.Common.Behaviours;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Entities.FuelLogs.Exceptions;
using Domain.Models.Evidence;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.FuelLogs.Commands
{
    public record ApproveFuelLogCommand : ICompanyOperation, IRequest<Either<FuelLogException, FuelLog>>
    {
        public required Guid Id { get; init; }
        public required Guid ApprovedByUserId { get; init; }
    }

    public record RejectFuelLogCommand : ICompanyOperation, IRequest<Either<FuelLogException, FuelLog>>
    {
        public required Guid Id { get; init; }
        public required Guid ApprovedByUserId { get; init; }
        public string? Note { get; init; }
    }

    public class ApproveFuelLogCommandHandler(
        IVehicleOperationQueries operationQueries,
        IFuelLogRepository repository,
        IActionEvidence evidence)
        : IRequestHandler<ApproveFuelLogCommand, Either<FuelLogException, FuelLog>>
    {
        public async Task<Either<FuelLogException, FuelLog>> Handle(
            ApproveFuelLogCommand request,
            CancellationToken cancellationToken)
        {
            var id = new FuelLogId(request.Id);
            var log = await operationQueries.GetFuelLogByIdAsync(id, cancellationToken);

            return await log.MatchAsync(
                entity => Approve(entity, new UserId(request.ApprovedByUserId), cancellationToken),
                () => new FuelLogNotFoundException(id));
        }

        private async Task<Either<FuelLogException, FuelLog>> Approve(
            FuelLog entity,
            UserId approvedBy,
            CancellationToken cancellationToken)
        {
            if (entity.Status != FuelLogStatus.Pending)
                return new FuelLogAlreadyReviewedException(entity.Id);

            try
            {
                entity.Approve(approvedBy);
                var approved = await repository.UpdateAsync(entity, cancellationToken);
                if (entity.UserId == approvedBy)
                    await evidence.FlagSelfApprovedAsync(AttentionSubjects.FuelLog, entity.Id.Value, cancellationToken);
                return approved;
            }
            catch (Exception ex)
            {
                return new UnhandledFuelLogException(entity.Id, ex);
            }
        }
    }

    public class RejectFuelLogCommandHandler(
        IVehicleOperationQueries operationQueries,
        IFuelLogRepository repository)
        : IRequestHandler<RejectFuelLogCommand, Either<FuelLogException, FuelLog>>
    {
        public async Task<Either<FuelLogException, FuelLog>> Handle(
            RejectFuelLogCommand request,
            CancellationToken cancellationToken)
        {
            var id = new FuelLogId(request.Id);
            var log = await operationQueries.GetFuelLogByIdAsync(id, cancellationToken);

            return await log.MatchAsync(
                entity => Reject(entity, new UserId(request.ApprovedByUserId), request.Note, cancellationToken),
                () => new FuelLogNotFoundException(id));
        }

        private async Task<Either<FuelLogException, FuelLog>> Reject(
            FuelLog entity,
            UserId approvedBy,
            string? note,
            CancellationToken cancellationToken)
        {
            if (entity.Status != FuelLogStatus.Pending)
                return new FuelLogAlreadyReviewedException(entity.Id);

            try
            {
                entity.Reject(approvedBy, note);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledFuelLogException(entity.Id, ex);
            }
        }
    }
}
