using Application.Common.Behaviours;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.ToolLiabilities.Exceptions;
using Domain.Models.ToolLiabilities;
using LanguageExt;
using MediatR;

namespace Application.Entities.ToolLiabilities.Commands
{
    /// <summary>Компанія списала збиток: зобов'язання закривається без відшкодування.</summary>
    public record WriteOffToolLiabilityCommand : ICompanyOperation, IRequest<Either<ToolLiabilityException, ToolLiability>>
    {
        public required Guid ToolLiabilityId { get; init; }
        public string? Note { get; init; }
    }

    public class WriteOffToolLiabilityCommandHandler(
        IToolLiabilityQueries queries,
        IToolLiabilityRepository repository)
        : IRequestHandler<WriteOffToolLiabilityCommand, Either<ToolLiabilityException, ToolLiability>>
    {
        public async Task<Either<ToolLiabilityException, ToolLiability>> Handle(
            WriteOffToolLiabilityCommand request,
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
                entity.WriteOff(request.Note);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledToolLiabilityException(id, ex);
            }
        }
    }
}
