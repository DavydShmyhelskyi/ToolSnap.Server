using Application.Common.Behaviours;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.ToolAssignments.Exceptions;
using Domain.Models.ToolAssignments;
using Domain.Models.Users;
using FluentValidation;
using LanguageExt;
using MediatR;

namespace Application.Entities.ToolAssignments.Commands;

/// <summary>
/// Скасування помилкової видачі: запис лишається в історії з тим, хто, коли й чому.
/// Інструмент стає вільним, зобов'язання закривається без суми, запит на передачу скасовується.
/// </summary>
public record CancelToolAssignmentCommand : ICompanyOperation, IRequest<Either<ToolAssignmentException, ToolAssignment>>
{
    public required Guid ToolAssignmentId { get; init; }
    public required Guid CancelledBy { get; init; }
    public required string Reason { get; init; }
}

public class CancelToolAssignmentCommandValidator : AbstractValidator<CancelToolAssignmentCommand>
{
    public CancelToolAssignmentCommandValidator()
    {
        RuleFor(x => x.ToolAssignmentId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Вкажіть причину скасування.").MaximumLength(1000);
    }
}

public class CancelToolAssignmentCommandHandler(
    IToolAssignmentQueries assignments,
    IToolAssignmentsRepository repository,
    IToolLiabilityQueries liabilityQueries,
    IToolLiabilityRepository liabilities,
    IToolTransferRepository transfers,
    IApplicationDbContext dbContext)
    : IRequestHandler<CancelToolAssignmentCommand, Either<ToolAssignmentException, ToolAssignment>>
{
    public async Task<Either<ToolAssignmentException, ToolAssignment>> Handle(
        CancelToolAssignmentCommand request, CancellationToken cancellationToken)
    {
        var id = new ToolAssignmentId(request.ToolAssignmentId);
        var entity = (await assignments.GetByIdAsync(id, cancellationToken)).MatchUnsafe(a => a, () => null);
        if (entity is null)
            return new ToolAssignmentNotFoundException(id);
        if (entity.ReturnedAt is not null)
            return new ToolAssignmentAlreadyReturnedException(id);

        using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
        try
        {
            entity.Cancel(new UserId(request.CancelledBy), request.Reason);
            var result = await repository.UpdateAsync(entity, cancellationToken);
            await transfers.CancelForAssignmentAsync(id, cancellationToken);

            // Відкритих записів може бути кілька (борг попереднього стану й поточна відповідальність).
            var open = await liabilityQueries.GetOpenByToolAssignmentIdAsync(id, cancellationToken);
            while (open.IsSome)
            {
                var liability = open.MatchUnsafe(l => l, () => null)!;
                liability.CloseAsCancelled();
                await liabilities.UpdateAsync(liability, cancellationToken);
                open = await liabilityQueries.GetOpenByToolAssignmentIdAsync(id, cancellationToken);
            }

            transaction.Commit();
            return result;
        }
        catch (Exception ex)
        {
            transaction.Rollback();
            return new UnhandledToolAssignmentException(id, ex);
        }
    }
}
