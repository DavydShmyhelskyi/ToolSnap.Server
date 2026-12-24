namespace Application.Common.Settings;

public class SubscriptionSettings
{
    public const string SectionName = "Subscription";

    /// <summary>
    /// Вимкнути перевірку підписки (лише для тестів). Увімкнена перевірка пускає до даних
    /// компанії лише з оплаченим періодом.
    /// </summary>
    public bool Enforce { get; init; } = true;

    /// <summary>Після кінця періоду сервіс ще стільки днів працює повністю.</summary>
    public int GraceDays { get; init; } = 30;

    /// <summary>Дії, зроблені на телефоні до обмеження, приймаються ще стільки днів.</summary>
    public int AcceptOfflineActionsDays { get; init; } = 14;

    /// <summary>Перше нагадування — за стільки днів до кінця періоду.</summary>
    public int ReminderDaysBefore { get; init; } = 7;

    /// <summary>Далі нагадуємо через кожні стільки днів, доки не оплачено.</summary>
    public int ReminderEveryDays { get; init; } = 3;

    public string Currency { get; init; } = "UAH";

    /// <summary>Тимчасові ціни; справжні задаються в конфігурації.</summary>
    public decimal PriceMonth { get; init; } = 300;
    public decimal PriceQuarter { get; init; } = 800;
    public decimal PriceYear { get; init; } = 3000;

    /// <summary>Адреса панелі адміністратора, яку показуємо власнику компанії після оплати.</summary>
    public string AdminPanelUrl { get; init; } = string.Empty;

    /// <summary>
    /// Заглушка оплати (миттєвий «успіх») працює лише в Development, якщо її явно не
    /// дозволено в конфігурації.
    /// </summary>
    public bool AllowStubPayments { get; init; }
}
