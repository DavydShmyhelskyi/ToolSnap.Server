using Application.Common.Interfaces.Queries;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolLiabilities;
using Domain.Models.Tools;
using Domain.Models.Users;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class ToolLiabilityQueries(ApplicationDbContext context) : IToolLiabilityQueries
    {
        // Інструмент і час видачі читаються через призначення, тому воно
        // підвантажується завжди (ToolLiabilityDto бере звідти ToolId).
        // Заявки про відшкодування з квитанціями теж потрібні кожному DTO.
        private IQueryable<ToolLiability> Liabilities =>
            context.ToolLiabilities
                .Include(x => x.ToolAssignment)
                .Include(x => x.Claims)
                    .ThenInclude(c => c.Receipt);

        public async Task<IReadOnlyList<ToolLiability>> GetAllAsync(CancellationToken cancellationToken)
        {
            return await Liabilities
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync(cancellationToken);
        }

        public async Task<Option<ToolLiability>> GetByIdAsync(ToolLiabilityId id, CancellationToken cancellationToken)
        {
            var liability = await Liabilities
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            return liability != null ? Option<ToolLiability>.Some(liability) : Option<ToolLiability>.None;
        }

        public async Task<Option<ToolLiability>> GetOpenByToolAssignmentIdAsync(
            ToolAssignmentId assignmentId,
            CancellationToken cancellationToken)
        {
            // Поточна відповідальність (Open) має пріоритет перед невирішеним боргом попередника.
            var liability = await Liabilities
                .Where(x => x.ToolAssignmentId == assignmentId && x.ClosedAt == null)
                .OrderBy(x => x.Status)
                .FirstOrDefaultAsync(cancellationToken);
            return liability != null ? Option<ToolLiability>.Some(liability) : Option<ToolLiability>.None;
        }

        public async Task<IReadOnlyList<ToolLiability>> GetAllByToolAsync(ToolId toolId, CancellationToken cancellationToken)
        {
            return await Liabilities
                .Where(x => x.ToolAssignment!.ToolId == toolId)
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ToolLiability>> GetAllByWorkerAsync(UserId userId, CancellationToken cancellationToken)
        {
            return await Liabilities
                .Where(x => x.UserId == userId)
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ToolLiability>> GetOpenByWorkerAsync(UserId userId, CancellationToken cancellationToken)
        {
            return await Liabilities
                .Where(x => x.UserId == userId && x.ClosedAt == null)
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync(cancellationToken);
        }

        // Непогашені борги: інструмент пошкоджено або втрачено, відшкодування
        // ще не було і списання теж.
        public async Task<IReadOnlyList<ToolLiability>> GetNeedingAttentionAsync(CancellationToken cancellationToken)
        {
            return await Liabilities
                .Include(x => x.User)
                .Where(x => x.Status == ToolLiabilityStatus.DamageReported
                    || x.Claims.Any(c => c.Status == ToolLiabilityClaimStatus.Pending))
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ToolLiability>> GetOpenDebtsAsync(CancellationToken cancellationToken)
        {
            return await Liabilities
                .Where(x => x.ClosedAt == null
                    && (x.Status == ToolLiabilityStatus.Damaged || x.Status == ToolLiabilityStatus.Lost))
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ToolLiability>> GetOpenDebtsByWorkerAsync(
            UserId userId,
            CancellationToken cancellationToken)
        {
            return await Liabilities
                .Where(x => x.UserId == userId
                    && x.ClosedAt == null
                    && (x.Status == ToolLiabilityStatus.Damaged || x.Status == ToolLiabilityStatus.Lost))
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync(cancellationToken);
        }

        // Те, що бачить сам працівник: лише підтверджені адміністратором записи.
        public async Task<IReadOnlyList<ToolLiability>> GetConfirmedByWorkerAsync(
            UserId userId,
            CancellationToken cancellationToken)
        {
            return await Liabilities
                .Where(x => x.UserId == userId
                    && (x.Status == ToolLiabilityStatus.Damaged
                        || x.Status == ToolLiabilityStatus.Lost
                        || x.Status == ToolLiabilityStatus.Compensated
                        || x.Status == ToolLiabilityStatus.WrittenOff))
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync(cancellationToken);
        }

        public async Task<(decimal TotalValue, int ToolCount)> GetInventoryStatsAsync(CancellationToken cancellationToken)
        {
            var stats = await context.Tools
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalValue = g.Sum(t => t.Price),
                    ToolCount = g.Count()
                })
                .FirstOrDefaultAsync(cancellationToken);

            return stats is null ? (0m, 0) : (stats.TotalValue, stats.ToolCount);
        }

        public async Task<(decimal TotalValue, int ToolCount)> GetWorkerOnHandsStatsAsync(
            UserId userId,
            CancellationToken cancellationToken)
        {
            // "На руках" = відкриті зобовʼязання зі статусом Open; борги за
            // пошкоджене/втрачене рахуються окремо (GetWorkerDebtStatsAsync).
            var stats = await context.ToolLiabilities
                .Where(x => x.UserId == userId
                    && x.ClosedAt == null
                    && x.Status == ToolLiabilityStatus.Open)
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalValue = g.Sum(x => x.PriceAtAssignment),
                    ToolCount = g.Count()
                })
                .FirstOrDefaultAsync(cancellationToken);

            return stats is null ? (0m, 0) : (stats.TotalValue, stats.ToolCount);
        }

        public async Task<(decimal TotalDebt, int Count)> GetWorkerDebtStatsAsync(
            UserId userId,
            CancellationToken cancellationToken)
        {
            var stats = await context.ToolLiabilities
                .Where(x => x.UserId == userId
                    && x.ClosedAt == null
                    && (x.Status == ToolLiabilityStatus.Damaged || x.Status == ToolLiabilityStatus.Lost))
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalDebt = g.Sum(x => x.CompensationAmount ?? x.PriceAtAssignment),
                    Count = g.Count()
                })
                .FirstOrDefaultAsync(cancellationToken);

            return stats is null ? (0m, 0) : (stats.TotalDebt, stats.Count);
        }
    }
}
