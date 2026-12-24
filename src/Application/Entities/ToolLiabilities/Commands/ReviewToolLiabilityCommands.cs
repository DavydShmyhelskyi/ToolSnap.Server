using Application.Common.Behaviours;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.ToolLiabilities.Exceptions;
using Domain.Models.ToolLiabilities;
using LanguageExt;
using MediatR;

namespace Application.Entities.ToolLiabilities.Commands
{
    // Рішення адміністратора щодо записів про борг.

    /// <summary>Пошкодження не підтверджено: запис закривається без боргу.</summary>
    public record RejectToolLiabilityDamageCommand : ICompanyOperation, IRequest<Either<ToolLiabilityException, ToolLiability>>
    {
        public required Guid ToolLiabilityId { get; init; }
        public string? Note { get; init; }
    }

    public class RejectToolLiabilityDamageCommandHandler(
        IToolLiabilityQueries queries,
        IToolLiabilityRepository repository)
        : IRequestHandler<RejectToolLiabilityDamageCommand, Either<ToolLiabilityException, ToolLiability>>
    {
        public async Task<Either<ToolLiabilityException, ToolLiability>> Handle(
            RejectToolLiabilityDamageCommand request,
            CancellationToken cancellationToken)
        {
            var id = new ToolLiabilityId(request.ToolLiabilityId);

            var found = await queries.GetByIdAsync(id, cancellationToken);
            if (found.IsNone)
                return new ToolLiabilityNotFoundException(id);
            var entity = found.Match(l => l, () => throw new InvalidOperationException());

            if (entity.Status != ToolLiabilityStatus.DamageReported)
                return new ToolLiabilityNotPendingDamageException(id);

            try
            {
                if (await ToolOnHands.NeedsOpenRecordAsync(queries, entity, cancellationToken))
                    entity.RevertToOpen();
                else
                    entity.RejectDamage(request.Note);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledToolLiabilityException(id, ex);
            }
        }
    }

    /// <summary>Виправлення суми та примітки оформленого боргу.</summary>
    public record UpdateToolLiabilityCommand : ICompanyOperation, IRequest<Either<ToolLiabilityException, ToolLiability>>
    {
        public required Guid ToolLiabilityId { get; init; }
        public required decimal CompensationAmount { get; init; }
        public string? Note { get; init; }
    }

    public class UpdateToolLiabilityCommandHandler(
        IToolLiabilityQueries queries,
        IToolLiabilityRepository repository)
        : IRequestHandler<UpdateToolLiabilityCommand, Either<ToolLiabilityException, ToolLiability>>
    {
        public async Task<Either<ToolLiabilityException, ToolLiability>> Handle(
            UpdateToolLiabilityCommand request,
            CancellationToken cancellationToken)
        {
            var id = new ToolLiabilityId(request.ToolLiabilityId);

            var found = await queries.GetByIdAsync(id, cancellationToken);
            if (found.IsNone)
                return new ToolLiabilityNotFoundException(id);
            var entity = found.Match(l => l, () => throw new InvalidOperationException());

            if (entity.Status is not (ToolLiabilityStatus.Damaged or ToolLiabilityStatus.Lost
                or ToolLiabilityStatus.Compensated or ToolLiabilityStatus.WrittenOff))
                return new ToolLiabilityNotEditableException(id);

            try
            {
                entity.Edit(request.CompensationAmount, request.Note);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledToolLiabilityException(id, ex);
            }
        }
    }

    /// <summary>Квитанцію не прийнято: борг лишається, можна подати нову.</summary>
    public record RejectToolLiabilityClaimCommand : ICompanyOperation, IRequest<Either<ToolLiabilityException, ToolLiability>>
    {
        public required Guid ToolLiabilityId { get; init; }
        public string? Note { get; init; }
    }

    public class RejectToolLiabilityClaimCommandHandler(
        IToolLiabilityQueries queries,
        IToolLiabilityRepository repository)
        : IRequestHandler<RejectToolLiabilityClaimCommand, Either<ToolLiabilityException, ToolLiability>>
    {
        public async Task<Either<ToolLiabilityException, ToolLiability>> Handle(
            RejectToolLiabilityClaimCommand request,
            CancellationToken cancellationToken)
        {
            var id = new ToolLiabilityId(request.ToolLiabilityId);

            var found = await queries.GetByIdAsync(id, cancellationToken);
            if (found.IsNone)
                return new ToolLiabilityNotFoundException(id);
            var entity = found.Match(l => l, () => throw new InvalidOperationException());

            if (entity.PendingClaim is not { } claim)
                return new ToolLiabilityNoPendingClaimException(id);

            try
            {
                claim.Reject(request.Note);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledToolLiabilityException(id, ex);
            }
        }
    }

    /// <summary>
    /// Прибирає запис про борг разом із квитанціями. Якщо інструмент ще на
    /// руках, запис не видаляється, а повертається у звичайний стан: інакше
    /// видача лишилась би без матеріальної відповідальності.
    /// </summary>
    public record DeleteToolLiabilityCommand : ICompanyOperation, IRequest<Either<ToolLiabilityException, ToolLiability>>
    {
        public required Guid ToolLiabilityId { get; init; }
    }

    public class DeleteToolLiabilityCommandHandler(
        IToolLiabilityQueries queries,
        IToolLiabilityRepository repository,
        IStoredFileRepository fileRepository,
        IFileStorage fileStorage)
        : IRequestHandler<DeleteToolLiabilityCommand, Either<ToolLiabilityException, ToolLiability>>
    {
        public async Task<Either<ToolLiabilityException, ToolLiability>> Handle(
            DeleteToolLiabilityCommand request,
            CancellationToken cancellationToken)
        {
            var id = new ToolLiabilityId(request.ToolLiabilityId);

            var found = await queries.GetByIdAsync(id, cancellationToken);
            if (found.IsNone)
                return new ToolLiabilityNotFoundException(id);
            var entity = found.Match(l => l, () => throw new InvalidOperationException());

            // «На руках» та історію повернень/передач видаляти не можна.
            if (entity.Status is ToolLiabilityStatus.Open or ToolLiabilityStatus.Returned
                or ToolLiabilityStatus.Transferred or ToolLiabilityStatus.Cancelled)
                return new ToolLiabilityNotEditableException(id);

            try
            {
                var claims = entity.Claims.ToList();
                var receipts = claims.Where(c => c.Receipt is not null).Select(c => c.Receipt!).ToList();
                if (claims.Count > 0)
                    await repository.DeleteClaimsAsync(claims, cancellationToken);

                var onHands = entity.IsOpen && await ToolOnHands.NeedsOpenRecordAsync(queries, entity, cancellationToken);
                ToolLiability result;
                if (onHands)
                {
                    entity.RevertToOpen();
                    result = await repository.UpdateAsync(entity, cancellationToken);
                }
                else
                {
                    result = await repository.DeleteAsync(entity, cancellationToken);
                }

                foreach (var receipt in receipts)
                {
                    await fileRepository.DeleteAsync(receipt, cancellationToken);
                    await fileStorage.DeleteAsync(receipt.StorageKey, cancellationToken);
                }

                return result;
            }
            catch (Exception ex)
            {
                return new UnhandledToolLiabilityException(id, ex);
            }
        }
    }
}
