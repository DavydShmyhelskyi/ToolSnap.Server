using Domain.Models.Subscriptions;

namespace Application.Common.Interfaces.Repositories;

public interface ISubscriptionRepository
{
    /// <summary>Підписка компанії в будь-якому контексті (для служб, що працюють поза запитом).</summary>
    Task<Subscription?> FindAsync(Guid companyId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Subscription>> AllAsync(CancellationToken cancellationToken);
    Task AddAsync(Subscription subscription, CancellationToken cancellationToken);
    Task AddPaymentAsync(Payment payment, CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
}
