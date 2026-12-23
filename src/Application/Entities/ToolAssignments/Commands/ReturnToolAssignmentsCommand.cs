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
using static LanguageExt.Prelude;

namespace Application.Entities.ToolAssignments.Commands
{
    public record ReturnToolAssignmentsCommandItem
    {
        public required Guid ToolAssignmentId { get; init; }
        public required Guid LocationId { get; init; }
        public required Guid ReturnedDetectedToolId { get; init; }
        // Пошкодження можна оформити й у пакеті, а не лише поштучно.
        public bool Damaged { get; init; }
        public string? DamageNote { get; init; }
    }

    public record ReturnToolAssignmentsCommand
        : ICompanyOperation, IRequest<Either<ToolAssignmentException, IReadOnlyList<ToolAssignment>>>
    {
        public required IReadOnlyList<ReturnToolAssignmentsCommandItem> Items { get; init; }
        /// <summary>За ким видачі мають бути досі; <c>null</c> — адміністрація повертає за будь-кого.</summary>
        public Guid? Holder { get; init; }
        /// <summary>Докази дії; <c>null</c> — внутрішній виклик сервера.</summary>
        public ActionEvidenceInput? Evidence { get; init; }
    }

    public class ReturnToolAssignmentsCommandHandler(
        IToolAssignmentQueries toolAssignmentQueries,
        IToolLiabilityQueries liabilityQueries,
        ILocationsQueries locationsQueries,
        IDetectedToolQueries detectedToolQueries,
        IToolAssignmentsRepository repository,
        IToolLiabilityRepository liabilityRepository,
        IToolTransferRepository pendingTransfers,
        IApplicationDbContext dbContext,
        IActionEvidence evidence)
        : IRequestHandler<ReturnToolAssignmentsCommand, Either<ToolAssignmentException, IReadOnlyList<ToolAssignment>>>
    {
        public async Task<Either<ToolAssignmentException, IReadOnlyList<ToolAssignment>>> Handle(
            ReturnToolAssignmentsCommand request,
            CancellationToken cancellationToken)
        {
            var toUpdate = new List<ToolAssignment>(request.Items.Count);
            var assignmentIds = new List<ToolAssignmentId>(request.Items.Count);
            var sessions = new Dictionary<Guid, Guid>(request.Items.Count);

            foreach (var item in request.Items)
            {
                var toolAssignmentId = new ToolAssignmentId(item.ToolAssignmentId);
                var locationId = new LocationId(item.LocationId);
                var detectedToolId = new DetectedToolId(item.ReturnedDetectedToolId);

                var toolAssignmentOpt = await toolAssignmentQueries.GetByIdAsync(toolAssignmentId, cancellationToken);
                if (toolAssignmentOpt.IsNone)
                    return new ToolAssignmentNotFoundException(toolAssignmentId);

                var toolAssignment = toolAssignmentOpt.Match(a => a, () => throw new InvalidOperationException());

                if (request.Holder is { } holder && toolAssignment.UserId.Value != holder)
                    return new ToolAssignmentNotFoundException(toolAssignmentId);

                // Перевіряємо всі позиції до того, як змінити першу: пакет або весь, або ніяк.
                if (toolAssignment.ReturnedAt is not null)
                    return new ToolAssignmentAlreadyReturnedException(toolAssignmentId);

                var location = await locationsQueries.GetByIdAsync(locationId, cancellationToken);
                if (location.IsNone)
                    return new LocationNotFoundForToolAssignmentException(locationId);

                var detectedTool = await detectedToolQueries.GetByIdAsync(detectedToolId, cancellationToken);
                if (detectedTool.IsNone)
                    return new DetectedToolNotFoundForToolAssignmentException(detectedToolId);

                sessions[toolAssignmentId.Value] =
                    detectedTool.MatchUnsafe(d => d.PhotoSessionId.Value, () => Guid.Empty);
                if (request.Evidence is { } input
                    && await evidence.CheckPhotoAsync(input, sessions[toolAssignmentId.Value], [], cancellationToken,
                        new PhotoReuse(EvidenceActions.Return, toolAssignment.ToolId.Value)) is { } refusal)
                    return new ToolAssignmentEvidenceException(refusal);

                toolAssignment.Return(locationId, detectedToolId);
                if (item.Damaged)
                    toolAssignment.MarkDamaged(item.DamageNote);
                toUpdate.Add(toolAssignment);
                assignmentIds.Add(toolAssignmentId);
            }

            using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
            try
            {
                var result = await repository.UpdateRangeAsync(toUpdate, cancellationToken);

                foreach (var assignmentId in assignmentIds)
                {
                    await pendingTransfers.CancelForAssignmentAsync(assignmentId, cancellationToken);

                    var liabilityOpt = await liabilityQueries.GetOpenByToolAssignmentIdAsync(assignmentId, cancellationToken);
                    await liabilityOpt.IfSomeAsync(async liability =>
                    {
                        // Уже оформлений адміністратором борг повернення не змінює.
                        if (liability.Status != ToolLiabilityStatus.Open)
                            return;

                        // Пошкодження стає боргом лише після підтвердження
                        // адміністратором - він же визначає суму.
                        var item = request.Items.First(i => i.ToolAssignmentId == assignmentId.Value);
                        if (item.Damaged)
                            liability.ReportDamage(item.DamageNote);
                        else
                            liability.CloseAsReturned();
                        await liabilityRepository.UpdateAsync(liability, cancellationToken);
                    });
                }

                if (request.Evidence is { } input)
                    foreach (var assignment in toUpdate)
                        await evidence.RecordAsync(new EvidenceRecord(input, AttentionSubjects.ToolAssignment,
                            assignment.Id.Value, EvidenceActions.Return, sessions[assignment.Id.Value],
                            assignment.ReturnedLocationId!.Value, assignment.ToolId.Value,
                            assignment.ReturnedDetectedToolId!.Value), cancellationToken);

                transaction.Commit();
                return Right<ToolAssignmentException, IReadOnlyList<ToolAssignment>>(result);
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return new UnhandledToolAssignmentException(ToolAssignmentId.Empty(), ex);
            }
        }
    }
}