using Application.Common.Behaviours;
using Application.Common.Interfaces;
using Application.Common.Persistence;
using Application.Common.Availability;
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
using Domain.Models.Tools;
using Domain.Models.Users;
using LanguageExt;
using MediatR;

namespace Application.Entities.ToolAssignments.Commands
{
    public record CreateToolAssignmentCommand : ICompanyOperation, IRequest<Either<ToolAssignmentException, ToolAssignment>>
    {
        public required Guid TakenDetectedToolId { get; init; }
        public required Guid ToolId { get; init; }
        public required Guid UserId { get; init; }
        public required Guid LocationId { get; init; }
        public DateTime? DueAt { get; init; }
        /// <summary>Коли взято насправді (дія з телефона офлайн); <c>null</c> — зараз.</summary>
        public DateTime? At { get; init; }
        /// <summary>Докази дії; <c>null</c> — внутрішній виклик сервера.</summary>
        public ActionEvidenceInput? Evidence { get; init; }
    }

    public class CreateToolAssignmentCommandHandler(
        IToolAssignmentsRepository repository,
        IToolLiabilityRepository liabilityRepository,
        IApplicationDbContext dbContext,
        IDetectedToolQueries detectedToolQueries,
        IToolsQueries toolsQueries,
        IUsersQueries usersQueries,
        ILocationsQueries locationsQueries,
        IRentalQueries rentalQueries,
        IToolStatusQueries toolStatuses,
        IToolAssignmentQueries assignments,
        IActionEvidence evidence)
        : IRequestHandler<CreateToolAssignmentCommand, Either<ToolAssignmentException, ToolAssignment>>
    {
        public async Task<Either<ToolAssignmentException, ToolAssignment>> Handle(
            CreateToolAssignmentCommand request,
            CancellationToken cancellationToken)
        {
            var takenDetectedToolId = new DetectedToolId(request.TakenDetectedToolId);
            var toolId = new ToolId(request.ToolId);
            var userId = new UserId(request.UserId);
            var locationId = new LocationId(request.LocationId);

            var detectedTool = await detectedToolQueries.GetByIdAsync(takenDetectedToolId, cancellationToken);
            if (detectedTool.IsNone)
                return new DetectedToolNotFoundForToolAssignmentException(takenDetectedToolId);

            var toolOpt = await toolsQueries.GetByIdAsync(toolId, cancellationToken);
            if (toolOpt.IsNone)
                return new ToolNotFoundForToolAssignmentException(toolId);
            if (await toolStatuses.IsBlockedAsync(toolOpt.MatchUnsafe(t => t, () => null)!, cancellationToken))
                return new ToolUnavailableException(toolId);
            if (await rentalQueries.IsRentedAsync(toolId, cancellationToken))
                return new ToolRentedException();

            var user = await usersQueries.GetByIdAsync(userId, cancellationToken);
            if (user.IsNone)
                return new UserNotFoundForToolAssignmentException(userId);

            var location = await locationsQueries.GetByIdAsync(locationId, cancellationToken);
            if (location.IsNone)
                return new LocationNotFoundForToolAssignmentException(locationId);

            var tool = toolOpt.Match(t => t, () => null!);

            if (request.Evidence is { } input
                && await evidence.CheckPhotoAsync(input, SessionOf(detectedTool), [], cancellationToken,
                    new PhotoReuse(EvidenceActions.Take, request.ToolId)) is { } refusal)
                return new ToolAssignmentEvidenceException(refusal);

            return await CreateEntity(request, tool.Price, SessionOf(detectedTool), cancellationToken);
        }

        private static Guid? SessionOf(Option<DetectedTool> detected) =>
            detected.MatchUnsafe(d => d.PhotoSessionId.Value, () => (Guid?)null);

        private async Task<Either<ToolAssignmentException, ToolAssignment>> CreateEntity(
            CreateToolAssignmentCommand request,
            decimal toolPrice,
            Guid? sessionId,
            CancellationToken cancellationToken)
        {
            using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
            try
            {
                var now = request.At ?? DateTime.UtcNow;
                // Годинник телефона може відставати, але взяти раніше, ніж повернув попередній, не можна: за порядком
                // видач визначають, хто відповідає за пошкодження.
                if (await assignments.LastReturnedAtAsync(new ToolId(request.ToolId), cancellationToken) is { } freeSince
                    && now < freeSince)
                    now = freeSince;

                var newAssignment = ToolAssignment.New(
                    new DetectedToolId(request.TakenDetectedToolId),
                    new ToolId(request.ToolId),
                    new UserId(request.UserId),
                    new LocationId(request.LocationId),
                    now,
                    request.DueAt);

                var result = await repository.AddAsync(newAssignment, cancellationToken);

                // Інструмент і час видачі беруться з призначення, тому
                // зобовʼязання зберігає лише те, що не виводиться: носія і ціну.
                var liability = ToolLiability.New(
                    result.Id,
                    new UserId(request.UserId),
                    toolPrice);

                await liabilityRepository.AddAsync(liability, cancellationToken);

                if (request.Evidence is { } input)
                    await evidence.RecordAsync(new EvidenceRecord(input, AttentionSubjects.ToolAssignment,
                        result.Id.Value, EvidenceActions.Take, sessionId, request.LocationId, request.ToolId,
                        request.TakenDetectedToolId), cancellationToken);

                transaction.Commit();
                return result;
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                transaction.Rollback();
                return new ToolAlreadyTakenException();
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return new UnhandledToolAssignmentException(ToolAssignmentId.Empty(), ex);
            }
        }
    }
}