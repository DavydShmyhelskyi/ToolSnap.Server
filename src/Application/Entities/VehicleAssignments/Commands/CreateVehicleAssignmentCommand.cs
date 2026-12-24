using Application.Common.Behaviours;
using Application.Common.Interfaces.Queries;
using Application.Common.Evidence;
using Application.Common.Interfaces.Services;
using Domain.Models.Evidence;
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
    public record CreateVehicleAssignmentCommand : ICompanyOperation, IRequest<Either<VehicleAssignmentException, VehicleAssignment>>
    {
        public required Guid VehicleId { get; init; }
        public required Guid UserId { get; init; }
        public required Guid TakenLocationId { get; init; }
        public DateTime? DueAt { get; init; }
        /// <summary>Коли взято насправді (дія з телефона офлайн); <c>null</c> — зараз.</summary>
        public DateTime? At { get; init; }
        /// <summary>Докази дії; <c>null</c> — внутрішній виклик сервера.</summary>
        public ActionEvidenceInput? Evidence { get; init; }
    }

    public class CreateVehicleAssignmentCommandHandler(
        IVehicleAssignmentRepository repository,
        IVehicleOperationQueries operationQueries,
        IVehicleQueries vehicleQueries,
        IUsersQueries usersQueries,
        ILocationsQueries locationsQueries,
        IVehicleCondition conditions,
        IActionEvidence evidence)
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

            var condition = await conditions.OfAsync(request.VehicleId, cancellationToken);
            if (condition is { WrittenOff: true })
                return new VehicleWrittenOffException();

            if (request.Evidence is { } input)
            {
                var kinds = await evidence.VehiclePhotoKindsAsync(request.VehicleId, cancellationToken);
                if ((await evidence.CheckPhotoAsync(input, input.PhotoSessionId, kinds, cancellationToken)
                     ?? await evidence.CheckVehicleAsync(input, request.VehicleId, cancellationToken)) is { } refusal)
                    return new VehicleAssignmentEvidenceException(refusal);
            }

            try
            {
                // Як і для інструмента: взяти раніше, ніж повернув попередній, не можна.
                var at = request.At;
                if (at is not null
                    && await operationQueries.LastReturnedAtAsync(vehicleId, cancellationToken) is { } freeSince
                    && at < freeSince)
                    at = freeSince;
                var assignment = VehicleAssignment.New(vehicleId, userId, locationId, request.DueAt, at);
                var added = await repository.AddAsync(assignment, cancellationToken);
                if (request.Evidence is { } proof)
                    await evidence.RecordAsync(new EvidenceRecord(proof, AttentionSubjects.VehicleAssignment,
                        added.Id.Value, EvidenceActions.Take, proof.PhotoSessionId, request.TakenLocationId),
                        cancellationToken);
                // Попередження показує телефон. Дія могла чекати мережі, доки статус змінили, тож не відхиляємо:
                // техніку вже взято, а адміністратор про це дізнається.
                if (condition is not null)
                    await conditions.ReportTakenAsync(request.VehicleId, condition, request.UserId,
                        AttentionSubjects.VehicleAssignment, added.Id.Value, EvidenceActions.Take, cancellationToken);
                return added;
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleAssignmentException(VehicleAssignmentId.Empty(), ex);
            }
        }
    }
}
