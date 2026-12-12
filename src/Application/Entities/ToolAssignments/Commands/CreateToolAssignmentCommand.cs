using Application.Common.Interfaces;
using Application.Common.Persistence;
using Application.Common.Availability;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.ToolAssignments.Exceptions;
using Domain.Models.DetectedTools;
using Domain.Models.Locations;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolLiabilities;
using Domain.Models.Tools;
using Domain.Models.Users;
using LanguageExt;
using MediatR;

namespace Application.Entities.ToolAssignments.Commands
{
    public record CreateToolAssignmentCommand : IRequest<Either<ToolAssignmentException, ToolAssignment>>
    {
        public required Guid TakenDetectedToolId { get; init; }
        public required Guid ToolId { get; init; }
        public required Guid UserId { get; init; }
        public required Guid LocationId { get; init; }
        public DateTime? DueAt { get; init; }
        /// <summary>Коли взято насправді (дія з телефона офлайн); <c>null</c> — зараз.</summary>
        public DateTime? At { get; init; }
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
        IToolStatusQueries toolStatuses)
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

            return await CreateEntity(request, tool.Price, cancellationToken);
        }

        private async Task<Either<ToolAssignmentException, ToolAssignment>> CreateEntity(
            CreateToolAssignmentCommand request,
            decimal toolPrice,
            CancellationToken cancellationToken)
        {
            using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
            try
            {
                var now = request.At ?? DateTime.UtcNow;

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