using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Common.Settings;
using Domain.Models.Subscriptions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services
{
    /// <summary>Обчислює стан підписки; результат тримає на час одного запиту.</summary>
    public class SubscriptionAccess(ISubscriptionRepository subscriptions, SubscriptionSettings settings)
        : ISubscriptionAccess
    {
        private readonly Dictionary<Guid, SubscriptionStatus> _cache = [];

        public async Task<SubscriptionStatus> GetAsync(Guid companyId, CancellationToken cancellationToken)
        {
            if (_cache.TryGetValue(companyId, out var cached))
                return cached;

            var subscription = settings.Enforce ? await subscriptions.FindAsync(companyId, cancellationToken) : null;
            return _cache[companyId] = SubscriptionStatus.Compute(settings, subscription?.ActiveUntil, DateTime.UtcNow);
        }
    }

    /// <summary>
    /// Заглушка оплати за інтерфейсом: платить «успішно» без грошей. Працює лише в
    /// Development або коли її явно дозволено; справжній провайдер підключають замість неї.
    /// </summary>
    public class StubPaymentProvider(
        IHostEnvironment environment,
        SubscriptionSettings settings,
        ILogger<StubPaymentProvider> logger) : IPaymentProvider
    {
        public string Name => "stub";

        public Task<PaymentResult?> ChargeAsync(
            Guid companyId, SubscriptionPeriod period, decimal amount, string currency,
            CancellationToken cancellationToken)
        {
            if (!environment.IsDevelopment() && !settings.AllowStubPayments)
                return Task.FromResult<PaymentResult?>(null);

            logger.LogWarning("Заглушка оплати: компанія {Company}, {Period}, {Amount} {Currency}.",
                companyId, period, amount, currency);
            return Task.FromResult<PaymentResult?>(new PaymentResult(true, $"stub-{Guid.NewGuid():N}"));
        }
    }
}
