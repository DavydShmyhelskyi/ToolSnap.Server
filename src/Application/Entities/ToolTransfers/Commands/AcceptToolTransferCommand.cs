using Application.Common.Behaviours;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Evidence;
using Application.Common.Interfaces.Services;
using Application.Common.Interfaces.Repositories;
using Application.Common.Availability;
using Application.Entities.ToolTransfers.Exceptions;
using Domain.Models.Evidence;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolLiabilities;
using Domain.Models.ToolTransfers;
using Domain.Models.Users;
using LanguageExt;
using MediatR;

namespace Application.Entities.ToolTransfers.Commands
{
    public record AcceptToolTransferCommand : ICompanyOperation, IRequest<Either<ToolTransferException, ToolTransfer>>
    {
        public required Guid TransferId { get; init; }
        public required Guid ToUserId { get; init; }
        /// <summary>Докази дії; <c>null</c> — внутрішній виклик сервера.</summary>
        public ActionEvidenceInput? Evidence { get; init; }
    }

    public class AcceptToolTransferCommandHandler(
        IToolTransferQueries transferQueries,
        IToolTransferRepository transferRepository,
        IToolAssignmentQueries assignmentQueries,
        IToolAssignmentsRepository assignmentRepository,
        IToolLiabilityQueries liabilityQueries,
        IToolLiabilityRepository liabilityRepository,
        IToolsQueries toolsQueries,
        IToolStatusQueries toolStatuses,
        IApplicationDbContext dbContext,
        IActionEvidence evidence,
        ITransferNotifications notifications)
        : IRequestHandler<AcceptToolTransferCommand, Either<ToolTransferException, ToolTransfer>>
    {
        public async Task<Either<ToolTransferException, ToolTransfer>> Handle(
            AcceptToolTransferCommand request,
            CancellationToken cancellationToken)
        {
            var transferId = new ToolTransferId(request.TransferId);
            var toUserId = new UserId(request.ToUserId);

            var transfer = await transferQueries.GetByIdAsync(transferId, cancellationToken);
            if (transfer.IsNone)
                return new ToolTransferNotFoundException(transferId);

            return await transfer.MatchAsync(
                t => AcceptTransfer(t, toUserId, request.Evidence, cancellationToken),
                () => Task.FromResult<Either<ToolTransferException, ToolTransfer>>(
                    new ToolTransferNotFoundException(transferId)));
        }

        private async Task<Either<ToolTransferException, ToolTransfer>> AcceptTransfer(
            ToolTransfer transfer,
            UserId requestingUserId,
            ActionEvidenceInput? input,
            CancellationToken cancellationToken)
        {
            if (transfer.Status != ToolTransferStatus.Pending)
                return new ToolTransferNotPendingException(transfer.Id);

            if (transfer.ToUserId != requestingUserId)
                return new ToolTransferUnauthorizedException(transfer.Id);

            var assignment = await assignmentQueries.GetByIdAsync(transfer.ToolAssignmentId, cancellationToken);
            if (assignment.IsNone)
                return new ToolAssignmentNotFoundForToolTransferException(transfer.ToolAssignmentId);

            var current = assignment.MatchUnsafe(a => a, () => null)!;
            if (current.ReturnedAt is not null)
                return new ToolTransferAssignmentClosedException(transfer.Id);

            var currentTool = (await toolsQueries.GetByIdAsync(current.ToolId, cancellationToken))
                .MatchUnsafe(t => t, () => null);
            if (currentTool is not null && await toolStatuses.IsBlockedAsync(currentTool, cancellationToken))
                return new ToolUnavailableForTransferException(transfer.Id);

            if (input is not null
                && await evidence.CheckPhotoAsync(input, input.PhotoSessionId, [], cancellationToken) is { } refusal)
                return new ToolTransferEvidenceException(refusal);

            using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
            try
            {
                var updated = await assignment.MatchAsync(
                    async a =>
                    {
                        a.Transfer(transfer.ToUserId);
                        await assignmentRepository.UpdateAsync(a, cancellationToken);

                        // Матеріальна відповідальність не "переїжджає" разом із
                        // призначенням: старе зобовʼязання закривається як
                        // Transferred, нове відкривається на нового носія з
                        // актуальною ціною інструмента.
                        var openLiability = await liabilityQueries
                            .GetOpenByToolAssignmentIdAsync(a.Id, cancellationToken);

                        await openLiability.IfSomeAsync(async liability =>
                        {
                            // Пошкодження без рішення чи вже оформлений борг лишаються
                            // за тим, на кому виникли: передача їх не закриває.
                            if (liability.Status != ToolLiabilityStatus.Open)
                                return;

                            liability.CloseAsTransferred();
                            await liabilityRepository.UpdateAsync(liability, cancellationToken);
                        });

                        var tool = await toolsQueries.GetByIdAsync(a.ToolId, cancellationToken);
                        var price = tool.Match(t => t.Price, () => 0m);

                        await liabilityRepository.AddAsync(
                            ToolLiability.New(a.Id, transfer.ToUserId, price),
                            cancellationToken);

                        transfer.Accept();
                        var accepted = await transferRepository.UpdateAsync(transfer, cancellationToken);
                        if (input is not null)
                            await evidence.RecordAsync(new EvidenceRecord(input, AttentionSubjects.ToolTransfer,
                                transfer.Id.Value, EvidenceActions.Accept, input.PhotoSessionId,
                                ToolId: a.ToolId.Value), cancellationToken);
                        return accepted;
                    },
                    () => Task.FromResult<ToolTransfer>(null!));

                transaction.Commit();
                await notifications.ToolAsync(transfer.Id.Value, cancellationToken);
                return updated;
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return new UnhandledToolTransferException(transfer.Id, ex);
            }
        }
    }
}
