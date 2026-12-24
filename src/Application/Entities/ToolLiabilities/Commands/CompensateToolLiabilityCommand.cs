using Application.Common.Behaviours;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.ToolLiabilities.Exceptions;
using Domain.Models.ToolLiabilities;
using LanguageExt;
using MediatR;

namespace Application.Entities.ToolLiabilities.Commands
{
    /// <summary>Працівник відшкодував збиток: зобов'язання закривається.</summary>
    public record CompensateToolLiabilityCommand : ICompanyOperation, IRequest<Either<ToolLiabilityException, ToolLiability>>
    {
        public required Guid ToolLiabilityId { get; init; }
        public decimal? Amount { get; init; }
        public string? Note { get; init; }
    }

    public class CompensateToolLiabilityCommandHandler(
        IToolLiabilityQueries queries,
        IToolLiabilityRepository repository)
        : IRequestHandler<CompensateToolLiabilityCommand, Either<ToolLiabilityException, ToolLiability>>
    {
        public async Task<Either<ToolLiabilityException, ToolLiability>> Handle(
            CompensateToolLiabilityCommand request,
            CancellationToken cancellationToken)
        {
            var id = new ToolLiabilityId(request.ToolLiabilityId);

            var liability = await queries.GetByIdAsync(id, cancellationToken);
            if (liability.IsNone)
                return new ToolLiabilityNotFoundException(id);

            var entity = liability.Match(l => l, () => throw new InvalidOperationException());

            // Закрите зобов'язання не змінюємо: воно вже частина історії.
            if (!entity.IsOpen)
                return new ToolLiabilityAlreadyClosedException(id);

            try
            {
                var stays = await ToolOnHands.StaysAfterSettlingAsync(queries, entity, cancellationToken);
                entity.Compensate(request.Amount, request.Note);
                var closed = await repository.UpdateAsync(entity, cancellationToken);
                if (stays)
                    await repository.AddAsync(
                        ToolLiability.New(entity.ToolAssignmentId, entity.UserId, entity.PriceAtAssignment), cancellationToken);
                return closed;
            }
            catch (Exception ex)
            {
                return new UnhandledToolLiabilityException(id, ex);
            }
        }
    }
}
