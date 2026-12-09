using Domain.Models;

namespace Domain.Models.Subscriptions;

public enum SubscriptionPeriod
{
    Month,
    Quarter,
    Year
}

public static class SubscriptionPeriods
{
    public static DateTime AddTo(this SubscriptionPeriod period, DateTime from) => period switch
    {
        SubscriptionPeriod.Month => from.AddMonths(1),
        SubscriptionPeriod.Quarter => from.AddMonths(3),
        _ => from.AddYears(1)
    };
}

/// <summary>
/// Оплачений період компанії. Рядка немає — компанія ще нічого не оплачувала (демо).
/// Стан (діє, додатковий місяць, обмежено) обчислюється з <see cref="ActiveUntil"/>.
/// </summary>
public class Subscription : ITenantOwned
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; set; }

    /// <summary>До якого моменту оплачено.</summary>
    public DateTime ActiveUntil { get; private set; }

    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private Subscription(Guid id, DateTime activeUntil, DateTime createdAt, DateTime updatedAt)
    {
        Id = id;
        ActiveUntil = activeUntil;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    public static Subscription New(Guid companyId, DateTime activeUntil)
    {
        var now = DateTime.UtcNow;
        return new Subscription(Guid.NewGuid(), activeUntil, now, now) { CompanyId = companyId };
    }

    /// <summary>
    /// Оплата продовжує поточний період; якщо він уже закінчився, відлік іде від дати
    /// оплати. Повертає початок оплаченого періоду.
    /// </summary>
    public DateTime Extend(SubscriptionPeriod period, DateTime now)
    {
        var from = ActiveUntil > now ? ActiveUntil : now;
        ActiveUntil = period.AddTo(from);
        UpdatedAt = now;
        return from;
    }
}

public static class PaymentStatuses
{
    public const string Paid = "paid";
    public const string Failed = "failed";
}

/// <summary>Спроба оплати. Суму й валюту фіксуємо на момент оплати: ціни в конфігурації змінюються.</summary>
public class Payment : ITenantOwned
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; set; }
    public SubscriptionPeriod Period { get; private set; }
    public decimal Amount { get; private set; }
    public string Currency { get; private set; }

    /// <summary>Хто прийняв оплату: <c>stub</c> або справжній провайдер.</summary>
    public string Provider { get; private set; }

    public string? ExternalId { get; private set; }
    public string Status { get; private set; }
    public DateTime CreatedAt { get; private set; }

    /// <summary>Початок і кінець оплаченого періоду.</summary>
    public DateTime? PaidFrom { get; private set; }
    public DateTime? PaidUntil { get; private set; }

    private Payment(Guid companyId, SubscriptionPeriod period, decimal amount, string currency, string provider)
    {
        Id = Guid.NewGuid();
        CompanyId = companyId;
        Period = period;
        Amount = amount;
        Currency = currency;
        Provider = provider;
        Status = PaymentStatuses.Failed;
        CreatedAt = DateTime.UtcNow;
    }

    public static Payment New(Guid companyId, SubscriptionPeriod period, decimal amount, string currency,
        string provider) => new(companyId, period, amount, currency, provider);

    public void MarkPaid(string? externalId, DateTime from, DateTime until)
    {
        Status = PaymentStatuses.Paid;
        ExternalId = externalId;
        PaidFrom = from;
        PaidUntil = until;
    }
}
