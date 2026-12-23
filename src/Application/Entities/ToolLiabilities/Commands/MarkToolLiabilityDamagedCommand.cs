using Application.Common.Behaviours;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.ToolLiabilities.Exceptions;
using Domain.Models.ToolLiabilities;
using LanguageExt;
using MediatR;

namespace Application.Entities.ToolLiabilities.Commands
{
    /// <summary>Інструмент пошкоджено: зобов'язання лишається відкритим боргом.</summary>
    public record MarkToolLiabilityDamagedCommand : ICompanyOperation, IRequest<Either<ToolLiabilityException, ToolLiability>>
    {
        public required Guid ToolLiabilityId { get; init; }
        public decimal? CompensationAmount { get; init; }
        public string? Note { get; init; }
    }

    public class MarkToolLiabilityDamagedCommandHandler(
        IToolLiabilityQueries queries,
        IToolLiabilityRepository repository)
        : IRequestHandler<MarkToolLiabilityDamagedCommand, Either<ToolLiabilityException, ToolLiability>>
    {
        public async Task<Either<ToolLiabilityException, ToolLiability>> Handle(
            MarkToolLiabilityDamagedCommand request,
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
                entity.MarkDamaged(request.CompensationAmount, request.Note);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledToolLiabilityException(id, ex);
            }
        }
    }
}
