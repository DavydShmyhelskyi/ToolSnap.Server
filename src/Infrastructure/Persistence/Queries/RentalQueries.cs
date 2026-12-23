using Application.Common.Interfaces.Queries;
using Domain.Models.Files;
using Domain.Models.Rentals;
using Domain.Models.Tools;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class RentalQueries(ApplicationDbContext context) : IRentalQueries
    {
        private IQueryable<Rental> Rentals =>
            context.Rentals.AsNoTracking()
                .Include(r => r.Renter)
                .Include(r => r.Creator)
                .Include(r => r.Items).ThenInclude(i => i.Tool).ThenInclude(t => t!.Model)
                .Include(r => r.Payments)
                .AsSplitQuery();

        public async Task<IReadOnlyList<Rental>> ListAsync(string? status, CancellationToken cancellationToken)
        {
            var query = Rentals;
            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(r => r.Status == status);
            return await query.OrderByDescending(r => r.StartsAt).ToListAsync(cancellationToken);
        }

        public Task<Rental?> GetAsync(Guid id, CancellationToken cancellationToken) =>
            Rentals.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        public async Task<IReadOnlyList<Renter>> RentersAsync(CancellationToken cancellationToken) =>
            await context.Renters.AsNoTracking().OrderBy(r => r.Name).ToListAsync(cancellationToken);

        public Task<bool> IsRentedAsync(ToolId toolId, CancellationToken cancellationToken) =>
            context.RentalItems.AnyAsync(i => i.ToolId == toolId && i.ReturnedAt == null, cancellationToken);

        public async Task<IReadOnlyList<Rental>> OverlappingAsync(
            DateTime from, DateTime to, CancellationToken cancellationToken) =>
            await Rentals
                .Where(r => r.Status != RentalStatuses.Cancelled
                            && r.StartsAt < to && (r.ClosedAt == null || r.ClosedAt > from))
                .ToListAsync(cancellationToken);

        public Task<decimal> ReceivedAsync(DateTime from, DateTime to, CancellationToken cancellationToken) =>
            context.RentalPayments
                .Where(p => p.PaidAt >= from && p.PaidAt < to
                            && (p.Kind == RentalPaymentKinds.Prepayment || p.Kind == RentalPaymentKinds.Final))
                .SumAsync(p => p.Amount, cancellationToken);

        public async Task<IReadOnlyList<Rental>> OpenAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken)
        {
            // Названі (змінені) — навіть закриті: телефон має дізнатися, що оренди вже немає.
            var query = ids is null
                ? Rentals.Where(r => r.Status == RentalStatuses.Open)
                : Rentals.Where(r => ids.Contains(r.Id) && r.Status == RentalStatuses.Open);
            return await query.OrderBy(r => r.DueAt).ToListAsync(cancellationToken);
        }

        public Task<StoredFile?> FileAsync(StoredFileId id, CancellationToken cancellationToken) =>
            context.Files.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id, cancellationToken);
    }
}
