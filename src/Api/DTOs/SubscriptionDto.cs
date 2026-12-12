using Application.Common.Interfaces.Services;
using Application.Common.Settings;
using Domain.Models.Subscriptions;

namespace Api.DTOs
{
    public record PlanDto(string Period, decimal Price);

    /// <param name="State"><c>demo</c>, <c>active</c>, <c>grace</c> або <c>restricted</c>.</param>
    /// <param name="AdminPanelUrl">Лише для оплаченої компанії: де відкривається панель.</param>
    /// <param name="Modules">Увімкнені модулі компанії; у демо — порожньо.</param>
    public record SubscriptionDto(
        string State,
        DateTime? ActiveUntil,
        DateTime? RestrictedFrom,
        string Currency,
        IReadOnlyList<PlanDto> Plans,
        string? AdminPanelUrl,
        IReadOnlyList<string> Modules)
    {
        public static SubscriptionDto From(
            SubscriptionStatus status,
            SubscriptionSettings settings,
            IReadOnlyList<string>? modules = null) => new(
            status.State.ToString().ToLowerInvariant(),
            status.ActiveUntil,
            status.RestrictedFrom,
            settings.Currency,
            [
                new("month", settings.PriceMonth),
                new("quarter", settings.PriceQuarter),
                new("year", settings.PriceYear)
            ],
            status.State is SubscriptionState.Active or SubscriptionState.Grace
                && !string.IsNullOrWhiteSpace(settings.AdminPanelUrl)
                ? settings.AdminPanelUrl
                : null,
            status.State == SubscriptionState.Demo ? [] : modules ?? []);
    }

    public record PayDto(string Period);
}
