using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.VehicleAssignments.Exceptions;
using Domain.Models.Locations;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleAssignments.Commands
{
    /// <summary>
    /// Закріпити техніку за водієм. Причіп чи агрегат закріплюється окремим
    /// викликом: це самостійна одиниця, яка може стояти в іншій локації.
    /// </summary>
    public record CreateVehicleAssignmentCommand : IRequest<Either<VehicleAssignmentException, VehicleAssignment>>
    {
        public required Guid VehicleId { get; init; }
        public required Guid UserId { get; init; }
        public required Guid TakenLocationId { get; init; }
        public DateTime? DueAt { get; init; }
        /// <summary>Коли взято насправді (дія з телефона офлайн); <c>null</c> — зараз.</summary>
        public DateTime? At { get; init; }
    }

    public class CreateVehicleAssignmentCommandHandler(
        IVehicleAssignmentRepository repository,
        IVehicleOperationQueries operationQueries,
        IVehicleQueries vehicleQueries,
        IUsersQueries usersQueries,
        ILocationsQueries locationsQueries)
        : IRequestHandler<CreateVehicleAssignmentCommand, Either<VehicleAssignmentException, VehicleAssignment>>
    {
        public async Task<Either<VehicleAssignmentException, VehicleAssignment>> Handle(
            CreateVehicleAssignmentCommand request,
            CancellationToken cancellationToken)
        {
            var vehicleId = new VehicleId(request.VehicleId);
            if ((await vehicleQueries.GetByIdAsync(vehicleId, cancellationToken)).IsNone)
                return new VehicleNotFoundForAssignmentException(vehicleId);

            var userId = new UserId(request.UserId);
            if ((await usersQueries.GetByIdAsync(userId, cancellationToken)).IsNone)
                return new UserNotFoundForAssignmentException(userId);

            var locationId = new LocationId(request.TakenLocationId);
            if ((await locationsQueries.GetByIdAsync(locationId, cancellationToken)).IsNone)
                return new LocationNotFoundForAssignmentException(locationId);

            var active = await operationQueries.GetActiveAssignmentAsync(vehicleId, cancellationToken);
            if (active.IsSome)
                return new VehicleAlreadyAssignedException(vehicleId);

            try
            {
                var assignment = VehicleAssignment.New(vehicleId, userId, locationId, request.DueAt, request.At);
                return await repository.AddAsync(assignment, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleAssignmentException(VehicleAssignmentId.Empty(), ex);
            }
        }
    }
}
