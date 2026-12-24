using Application.Common.Behaviours;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.ToolLiabilities.Exceptions;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolLiabilities;
using LanguageExt;
using MediatR;

namespace Application.Entities.ToolLiabilities.Commands
{
    /// <summary>Адміністратор додає борг вручну, напр. пошкодження виявлено пізніше.</summary>
    public record CreateToolLiabilityCommand : ICompanyOperation, IRequest<Either<ToolLiabilityException, ToolLiability>>
    {
        public required Guid ToolAssignmentId { get; init; }
        public bool Lost { get; init; }
        public decimal? CompensationAmount { get; init; }
        public string? Note { get; init; }
    }

    public class CreateToolLiabilityCommandHandler(
        IToolLiabilityQueries queries,
        IToolLiabilityRepository repository,
        IToolAssignmentQueries assignmentQueries,
        IToolsQueries toolsQueries)
        : IRequestHandler<CreateToolLiabilityCommand, Either<ToolLiabilityException, ToolLiability>>
    {
        public async Task<Either<ToolLiabilityException, ToolLiability>> Handle(
            CreateToolLiabilityCommand request,
            CancellationToken cancellationToken)
        {
            var assignmentId = new ToolAssignmentId(request.ToolAssignmentId);

            var found = await assignmentQueries.GetByIdAsync(assignmentId, cancellationToken);
            if (found.IsNone)
                return new ToolLiabilityAssignmentNotFoundException(assignmentId);
            var assignment = found.Match(a => a, () => throw new InvalidOperationException());

            var open = await queries.GetOpenByToolAssignmentIdAsync(assignmentId, cancellationToken);
            // Борг попереднього власника за цією ж видачею не заважає записати борг нинішньому.
            if (open.Exists(l => l.UserId == assignment.UserId))
                return new ToolLiabilityAlreadyOpenException(assignmentId);

            var tool = await toolsQueries.GetByIdAsync(assignment.ToolId, cancellationToken);
            var price = tool.Match(t => t.Price, () => 0m);

            try
            {
                var liability = ToolLiability.NewDebt(
                    assignmentId,
                    assignment.UserId,
                    price,
                    request.Lost ? ToolLiabilityStatus.Lost : ToolLiabilityStatus.Damaged,
                    request.CompensationAmount,
                    request.Note);

                await repository.AddAsync(liability, cancellationToken);
                return liability;
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new ToolLiabilityAlreadyOpenException(assignmentId);
            }
            catch (Exception ex)
            {
                return new UnhandledToolLiabilityException(ToolLiabilityId.Empty(), ex);
            }
        }
    }
}
