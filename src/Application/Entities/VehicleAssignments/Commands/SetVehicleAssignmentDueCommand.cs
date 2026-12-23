using Application.Common.Behaviours;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.VehicleAssignments.Exceptions;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleAssignments.Commands
{
    public record SetVehicleAssignmentDueCommand : ICompanyOperation, IRequest<Either<VehicleAssignmentException, VehicleAssignment>>
    {
        public required Guid Id { get; init; }
        public DateTime? DueAt { get; init; }
    }

    public class SetVehicleAssignmentDueCommandHandler(
        IVehicleOperationQueries operationQueries,
        IVehicleAssignmentRepository repository)
        : IRequestHandler<SetVehicleAssignmentDueCommand, Either<VehicleAssignmentException, VehicleAssignment>>
    {
        public async Task<Either<VehicleAssignmentException, VehicleAssignment>> Handle(
            SetVehicleAssignmentDueCommand request,
            CancellationToken cancellationToken)
        {
            var id = new VehicleAssignmentId(request.Id);
            var assignment = await operationQueries.GetAssignmentByIdAsync(id, cancellationToken);

            return await assignment.MatchAsync(
                entity => SetDue(entity, request.DueAt, cancellationToken),
                () => new VehicleAssignmentNotFoundException(id));
        }

        private async Task<Either<VehicleAssignmentException, VehicleAssignment>> SetDue(
            VehicleAssignment entity,
            DateTime? dueAt,
            CancellationToken cancellationToken)
        {
            try
            {
                entity.SetDue(dueAt);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleAssignmentException(entity.Id, ex);
            }
        }
    }
}
