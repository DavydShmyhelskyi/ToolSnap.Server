using Application.Common.Behaviours;
using Application.Common.Interfaces.Queries;
using Application.Common.Evidence;
using Application.Common.Interfaces.Services;
using Domain.Models.Evidence;
using Application.Common.Interfaces.Repositories;
using Application.Entities.VehicleAssignments.Exceptions;
using Domain.Models.Locations;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.VehicleAssignments.Commands
{
    public record ReturnVehicleAssignmentCommand : ICompanyOperation, IRequest<Either<VehicleAssignmentException, VehicleAssignment>>
    {
        /// <summary>За ким видача має бути досі; <c>null</c> — адміністрація повертає за будь-кого.</summary>
        public Guid? Holder { get; init; }
        public required Guid Id { get; init; }
        public required Guid ReturnedLocationId { get; init; }
        /// <summary>Коли повернуто насправді; <c>null</c> — зараз.</summary>
        public DateTime? At { get; init; }
        /// <summary>Докази дії; <c>null</c> — внутрішній виклик сервера.</summary>
        public ActionEvidenceInput? Evidence { get; init; }
    }

    public class ReturnVehicleAssignmentCommandHandler(
        IVehicleOperationQueries operationQueries,
        IVehicleAssignmentRepository repository,
        ILocationsQueries locationsQueries,
        IVehicleTransferRepository transferRepository,
        IActionEvidence evidence)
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
                entity => ReturnEntity(entity, locationId, request, cancellationToken),
                () => new VehicleAssignmentNotFoundException(id));
        }

        private async Task<Either<VehicleAssignmentException, VehicleAssignment>> ReturnEntity(
            VehicleAssignment entity,
            LocationId locationId,
            ReturnVehicleAssignmentCommand request,
            CancellationToken cancellationToken)
        {
            // Поки запит чекав черги, техніку могли передати іншому.
            if (request.Holder is { } holder && entity.UserId.Value != holder)
                return new VehicleAssignmentNotFoundException(entity.Id);
            if (entity.ReturnedAt is not null)
                return new VehicleAssignmentAlreadyReturnedException(entity.Id);

            if (request.Evidence is { } input)
            {
                var kinds = await evidence.VehiclePhotoKindsAsync(entity.VehicleId.Value, cancellationToken);
                if ((await evidence.CheckPhotoAsync(input, input.PhotoSessionId, kinds, cancellationToken)
                     ?? await evidence.CheckVehicleAsync(input, entity.VehicleId.Value, cancellationToken)) is { } refusal)
                    return new VehicleAssignmentEvidenceException(refusal);
            }

            try
            {
                entity.Return(locationId, request.At);
                var result = await repository.UpdateAsync(entity, cancellationToken);
                // Запит на передачу, що чекає відповіді, без закріплення не має сенсу.
                await transferRepository.CancelForAssignmentAsync(entity.Id, cancellationToken);
                if (request.Evidence is { } proof)
                    await evidence.RecordAsync(new EvidenceRecord(proof, AttentionSubjects.VehicleAssignment,
                        entity.Id.Value, EvidenceActions.Return, proof.PhotoSessionId, locationId.Value),
                        cancellationToken);
                return result;
            }
            catch (Exception ex)
            {
                return new UnhandledVehicleAssignmentException(entity.Id, ex);
            }
        }
    }
}
