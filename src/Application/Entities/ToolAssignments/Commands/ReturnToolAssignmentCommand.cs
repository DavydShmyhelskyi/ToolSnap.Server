using Application.Common.Behaviours;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Evidence;
using Application.Common.Interfaces.Services;
using Application.Common.Interfaces.Repositories;
using Application.Entities.ToolAssignments.Exceptions;
using Domain.Models.DetectedTools;
using Domain.Models.Evidence;
using Domain.Models.Locations;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolLiabilities;
using LanguageExt;
using MediatR;

namespace Application.Entities.ToolAssignments.Commands
{
    public record ReturnToolAssignmentCommand : ICompanyOperation, IRequest<Either<ToolAssignmentException, ToolAssignment>>
    {
        /// <summary>За ким видача має бути досі; <c>null</c> — адміністрація повертає за будь-кого.</summary>
        public Guid? Holder { get; init; }
        public required Guid ToolAssignmentId { get; init; }
        public required Guid LocationId { get; init; }
        public required Guid ReturnedDetectedToolId { get; init; }

        // Повернення з пошкодженням: призначення закривається, а матеріальна
        // відповідальність чекає на рішення адміністратора (DamageReported).
        public bool Damaged { get; init; }
        public decimal? CompensationAmount { get; init; }
        public string? DamageNote { get; init; }
        /// <summary>Коли повернуто насправді; <c>null</c> — зараз.</summary>
        public DateTime? At { get; init; }
        /// <summary>Докази дії; <c>null</c> — внутрішній виклик сервера.</summary>
        public ActionEvidenceInput? Evidence { get; init; }
    }

    public class ReturnToolAssignmentCommandHandler(
        IToolAssignmentQueries toolAssignmentQueries,
        IToolLiabilityQueries liabilityQueries,
        ILocationsQueries locationsQueries,
        IDetectedToolQueries detectedToolQueries,
        IToolAssignmentsRepository repository,
        IToolLiabilityRepository liabilityRepository,
        IToolTransferRepository pendingTransfers,
        IApplicationDbContext dbContext,
        IActionEvidence evidence)
        : IRequestHandler<ReturnToolAssignmentCommand, Either<ToolAssignmentException, ToolAssignment>>
    {
        public async Task<Either<ToolAssignmentException, ToolAssignment>> Handle(
            ReturnToolAssignmentCommand request,
            CancellationToken cancellationToken)
        {
            var toolAssignmentId = new ToolAssignmentId(request.ToolAssignmentId);
            var locationId = new LocationId(request.LocationId);
            var detectedToolId = new DetectedToolId(request.ReturnedDetectedToolId);

            var toolAssignment = await toolAssignmentQueries.GetByIdAsync(toolAssignmentId, cancellationToken);
            if (toolAssignment.IsNone)
                return new ToolAssignmentNotFoundException(toolAssignmentId);

            var location = await locationsQueries.GetByIdAsync(locationId, cancellationToken);
            if (location.IsNone)
                return new LocationNotFoundForToolAssignmentException(locationId);

            var detectedTool = await detectedToolQueries.GetByIdAsync(detectedToolId, cancellationToken);
            if (detectedTool.IsNone)
                return new DetectedToolNotFoundForToolAssignmentException(detectedToolId);

            // Поки запит чекав черги, інструмент могли передати іншому.
            if (request.Holder is { } holder && toolAssignment.Exists(ta => ta.UserId.Value != holder))
                return new ToolAssignmentNotFoundException(toolAssignmentId);

            // Друге повернення переписало б, коли й куди інструмент повернули насправді.
            if (toolAssignment.Exists(ta => ta.ReturnedAt is not null))
                return new ToolAssignmentAlreadyReturnedException(toolAssignmentId);

            var session = detectedTool.MatchUnsafe(d => d.PhotoSessionId.Value, () => (Guid?)null);
            if (request.Evidence is { } input
                && await evidence.CheckPhotoAsync(input, session, [], cancellationToken,
                    new PhotoReuse(EvidenceActions.Return,
                        toolAssignment.Match(a => a.ToolId.Value, () => Guid.Empty))) is { } refusal)
                return new ToolAssignmentEvidenceException(refusal);

            return await toolAssignment.MatchAsync(
                ta => SetReturnedLocation(ta, toolAssignmentId, locationId, detectedToolId, request, session, cancellationToken),
                () => new ToolAssignmentNotFoundException(toolAssignmentId));
        }

        private async Task<Either<ToolAssignmentException, ToolAssignment>> SetReturnedLocation(
            ToolAssignment entity,
            ToolAssignmentId toolAssignmentId,
            LocationId returnedLocationId,
            DetectedToolId returnedDetectedToolId,
            ReturnToolAssignmentCommand request,
            Guid? sessionId,
            CancellationToken cancellationToken)
        {
            using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
            try
            {
                entity.Return(returnedLocationId, returnedDetectedToolId, request.At);
                if (request.Damaged)
                    entity.MarkDamaged(request.DamageNote);
                var result = await repository.UpdateAsync(entity, cancellationToken);
                await pendingTransfers.CancelForAssignmentAsync(toolAssignmentId, cancellationToken);

                var liabilityOpt = await liabilityQueries.GetOpenByToolAssignmentIdAsync(toolAssignmentId, cancellationToken);
                await liabilityOpt.IfSomeAsync(async liability =>
                {
                    // Уже оформлений адміністратором борг повернення не змінює.
                    if (liability.Status != ToolLiabilityStatus.Open)
                        return;

                    // Суму визначає адміністратор, тому надіслану клієнтом не беремо.
                    if (request.Damaged)
                        liability.ReportDamage(request.DamageNote);
                    else
                        liability.CloseAsReturned();

                    await liabilityRepository.UpdateAsync(liability, cancellationToken);
                });

                if (request.Evidence is { } input)
                    await evidence.RecordAsync(new EvidenceRecord(input, AttentionSubjects.ToolAssignment,
                        toolAssignmentId.Value, EvidenceActions.Return, sessionId, returnedLocationId.Value,
                        entity.ToolId.Value, returnedDetectedToolId.Value), cancellationToken);

                transaction.Commit();
                return result;
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return new UnhandledToolAssignmentException(entity.Id, ex);
            }
        }
    }
}