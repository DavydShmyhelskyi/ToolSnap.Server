using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.VehicleAssignments.Exceptions;
using Domain.Models.Locations;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleAssignments.Commands
{
    public record ReturnVehicleAssignmentCommand : IRequest<Either<VehicleAssignmentException, VehicleAssignment>>
    {
        public required Guid Id { get; init; }
        public required Guid ReturnedLocationId { get; init; }
        /// <summary>Коли повернуто насправді; <c>null</c> — зараз.</summary>
        public DateTime? At { get; init; }
    }

    public class ReturnVehicleAssignmentCommandHandler(
        IVehicleOperationQueries operationQueries,
        IVehicleAssignmentRepository repository,
        ILocationsQueries locationsQueries,
        IVehicleTransferRepository transferRepository)
        : IRequestHandler<ReturnVehicleAssignmentCommand, Either<VehicleAssignmentException, VehicleAssignment>>
    {
        public async Task<Either<VehicleAssignmentException, VehicleAssignment>> Handle(
            ReturnVehicleAssignmentCommand request,
            CancellationToken cancellationToken)
        {
            var locationId = new LocationId(request.ReturnedLocationId);
            if ((await locationsQueries.GetByIdAsync(locationId, cancellationToken)).IsNone)
                return new LocationNotFoundForAssignmentException(locationId);

            var id = new VehicleAssignmentId(request.Id);
            var assignment = await operationQueries.GetAssignmentByIdAsync(id, cancellationToken);

            return await assignment.MatchAsync(
                entity => ReturnEntity(entity, locationId, request.At, cancellationToken),
                () => new VehicleAssignmentNotFoundException(id));
        }

        private async Task<Either<VehicleAssignmentException, VehicleAssignment>> ReturnEntity(
            VehicleAssignment entity,
            LocationId locationId,
            DateTime? at,
            CancellationToken cancellationToken)
        {
            if (entity.ReturnedAt is not null)
                return new VehicleAssignmentAlreadyReturnedException(entity.Id);

            try
            {
                entity.Return(locationId, at);
                var result = await repository.UpdateAsync(entity, cancellationToken);
                // Запит на передачу, що чекає відповіді, без закріплення не має сенсу.
                await transferRepository.CancelForAssignmentAsync(entity.Id, cancellationToken);
                return result;
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleAssignmentException(entity.Id, ex);
            }
        }
    }
}
