using Application.Common.Behaviours;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Common.Settings;
using Domain.Models.Subscriptions;
using LanguageExt;
using MediatR;

namespace Application.Entities.Subscriptions.Commands;

public abstract class SubscriptionException(string message) : Exception(message);

public class PaymentUnavailableException()
    : SubscriptionException("Оплата поки недоступна. Спробуйте пізніше.");

public class PaymentFailedException()
    : SubscriptionException("Оплата не пройшла. Гроші не списано.");

/// <summary>Оплата періоду власником компанії. Суму бере сервер із конфігурації, а не з запиту.</summary>
public record PaySubscriptionCommand : ICompanyOperation, IRequest<Either<SubscriptionException, SubscriptionStatus>>
{
    public required SubscriptionPeriod Period { get; init; }
}

public class PaySubscriptionCommandHandler(
    ISubscriptionRepository subscriptions,
    IPaymentProvider provider,
    SubscriptionSettings settings,
    ICurrentTenant tenant)
    : IRequestHandler<PaySubscriptionCommand, Either<SubscriptionException, SubscriptionStatus>>
{
    public static decimal PriceOf(SubscriptionSettings settings, SubscriptionPeriod period) => period switch
    {
        SubscriptionPeriod.Month => settings.PriceMonth,
        SubscriptionPeriod.Quarter => settings.PriceQuarter,
        _ => settings.PriceYear
    };

    public async Task<Either<SubscriptionException, SubscriptionStatus>> Handle(
        PaySubscriptionCommand request,
        CancellationToken cancellationToken)
    {
        var companyId = tenant.CompanyId;
        var amount = PriceOf(settings, request.Period);

        var result = await provider.ChargeAsync(companyId, request.Period, amount, settings.Currency, cancellationToken);
        if (result is null)
            return new PaymentUnavailableException();

        var payment = Payment.New(companyId, request.Period, amount, settings.Currency, provider.Name);
        if (!result.Succeeded)
        {
            await subscriptions.AddPaymentAsync(payment, cancellationToken);
            return new PaymentFailedException();
        }

        var now = DateTime.UtcNow;
        var subscription = await subscriptions.FindAsync(companyId, cancellationToken);
        DateTime from;
        if (subscription is null)
        {
            from = now;
            subscription = Subscription.New(companyId, request.Period.AddTo(now));
            await subscriptions.AddAsync(subscription, cancellationToken);
        }
        else
        {
            from = subscription.Extend(request.Period, now);
        }

        payment.MarkPaid(result.ExternalId, from, subscription.ActiveUntil);
        await subscriptions.AddPaymentAsync(payment, cancellationToken);
        await subscriptions.SaveAsync(cancellationToken);

        return SubscriptionStatus.Compute(settings, subscription.ActiveUntil, now);
    }
}
