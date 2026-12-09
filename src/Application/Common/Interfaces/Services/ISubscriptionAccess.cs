using Application.Common.Settings;
using Domain.Models.Subscriptions;

namespace Application.Common.Interfaces.Services;

public enum SubscriptionState
{
    /// <summary>Нічого не оплачено: лише демо на телефоні.</summary>
    Demo,

    /// <summary>Оплачений період.</summary>
    Active,

    /// <summary>Період закінчився, ще місяць усе працює.</summary>
    Grace,

    /// <summary>Перегляд і повернення, нові видачі й зміни заблоковані; дані на місці.</summary>
    Restricted
}

/// <param name="ActiveUntil">Кінець оплаченого періоду; <c>null</c> — не оплачувалось.</param>
/// <param name="RestrictedFrom">З якого моменту доступ обмежений (кінець додаткового місяця).</param>
public record SubscriptionStatus(SubscriptionState State, DateTime? ActiveUntil, DateTime? RestrictedFrom)
{
    public static SubscriptionStatus Compute(SubscriptionSettings settings, DateTime? activeUntil, DateTime now)
    {
        if (!settings.Enforce)
            return new(SubscriptionState.Active, activeUntil, null);
        if (activeUntil is not { } until)
            return new(SubscriptionState.Demo, null, null);

        var restrictedFrom = until.AddDays(settings.GraceDays);
        var state = now <= until ? SubscriptionState.Active
            : now <= restrictedFrom ? SubscriptionState.Grace
            : SubscriptionState.Restricted;
        return new(state, until, restrictedFrom);
    }

    /// <summary>Дія зроблена до обмеження й надійшла не надто пізно — її ще приймаємо.</summary>
    public bool AcceptsLateAction(SubscriptionSettings settings, DateTime occurredAt, DateTime receivedAt) =>
        State == SubscriptionState.Restricted
        && RestrictedFrom is { } from
        && occurredAt < from
        && receivedAt <= from.AddDays(settings.AcceptOfflineActionsDays);
}

/// <summary>Стан підписки компанії на цей момент. Рішення ухвалює лише сервер.</summary>
public interface ISubscriptionAccess
{
    Task<SubscriptionStatus> GetAsync(Guid companyId, CancellationToken cancellationToken);
}

/// <summary>Платіжний провайдер. Справжнього ще немає: його підключають замість заглушки.</summary>
public interface IPaymentProvider
{
    string Name { get; }

    /// <returns><c>null</c> — провайдер вимкнено; інакше результат оплати.</returns>
    Task<PaymentResult?> ChargeAsync(
        Guid companyId, SubscriptionPeriod period, decimal amount, string currency, CancellationToken cancellationToken);
}

public record PaymentResult(bool Succeeded, string? ExternalId);
