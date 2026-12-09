using Application.Common.Interfaces.Repositories;
using Domain.Models.Subscriptions;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories
{
    public class SubscriptionRepository(ApplicationDbContext context) : ISubscriptionRepository
    {
        // IgnoreQueryFilters: потрібна саме підписка названої компанії, і службам
        // поза запитом (нагадування) тенанта теж не потрібно.
        public Task<Subscription?> FindAsync(Guid companyId, CancellationToken cancellationToken) =>
            context.Subscriptions.IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.CompanyId == companyId, cancellationToken);

        public async Task<IReadOnlyList<Subscription>> AllAsync(CancellationToken cancellationToken) =>
            await context.Subscriptions.IgnoreQueryFilters().AsNoTracking().ToListAsync(cancellationToken);

        public async Task AddAsync(Subscription subscription, CancellationToken cancellationToken) =>
            await context.Subscriptions.AddAsync(subscription, cancellationToken);

        public async Task AddPaymentAsync(Payment payment, CancellationToken cancellationToken)
        {
            await context.Payments.AddAsync(payment, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        public Task SaveAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
    }
}
