using Application.Common.Interfaces.Queries;
using Domain.Models.Tools;
using Domain.Models.ToolTransfers;
using Domain.Models.Users;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class ToolTransferQueries(ApplicationDbContext context) : IToolTransferQueries
    {
        // Інструмент передачі відомий через призначення, тому фільтри за
        // інструментом ідуть join-ом (власного tool_id більше немає).
        private IQueryable<ToolTransfer> Transfers => context.ToolTransfers.Include(t => t.ToolAssignment);

        public async Task<IReadOnlyList<ToolTransfer>> GetAllAsync(CancellationToken cancellationToken)
        {
            return await Transfers.AsNoTracking().ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ToolTransfer>> GetPageAsync(
            int skip, int take, CancellationToken cancellationToken)
            => await Transfers
                .OrderByDescending(t => t.InitiatedAt).ThenBy(t => t.Id)
                .Skip(skip).Take(take)
                .ToListAsync(cancellationToken);

        public async Task<int> CountAsync(CancellationToken cancellationToken)
            => await context.ToolTransfers.CountAsync(cancellationToken);

        public async Task<Option<ToolTransfer>> GetByIdAsync(ToolTransferId id, CancellationToken cancellationToken)
        {
            var transfer = await Transfers
                .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
            return transfer != null ? Option<ToolTransfer>.Some(transfer) : Option<ToolTransfer>.None;
        }

        public async Task<Option<ToolTransfer>> GetPendingByToolIdAsync(ToolId toolId, CancellationToken cancellationToken)
        {
            var transfer = await Transfers
                .FirstOrDefaultAsync(
                    t => t.ToolAssignment!.ToolId == toolId && t.Status == ToolTransferStatus.Pending,
                    cancellationToken);
            return transfer != null ? Option<ToolTransfer>.Some(transfer) : Option<ToolTransfer>.None;
        }

        public async Task<IReadOnlyList<ToolTransfer>> GetAllByToolIdAsync(ToolId toolId, CancellationToken cancellationToken)
        {
            return await Transfers
                .Where(t => t.ToolAssignment!.ToolId == toolId)
                .OrderByDescending(t => t.InitiatedAt)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ToolTransfer>> GetAllByFromUserIdAsync(UserId userId, CancellationToken cancellationToken)
        {
            return await Transfers
                .Where(t => t.FromUserId == userId)
                .OrderByDescending(t => t.InitiatedAt)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ToolTransfer>> GetPendingByToUserIdAsync(UserId userId, CancellationToken cancellationToken)
        {
            return await Transfers
                .Where(t => t.ToUserId == userId && t.Status == ToolTransferStatus.Pending)
                .OrderByDescending(t => t.InitiatedAt)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ToolTransfer>> GetAllByToUserIdAsync(UserId userId, CancellationToken cancellationToken)
        {
            return await Transfers
                .Where(t => t.ToUserId == userId)
                .OrderByDescending(t => t.InitiatedAt)
                .ToListAsync(cancellationToken);
        }
    }
}
