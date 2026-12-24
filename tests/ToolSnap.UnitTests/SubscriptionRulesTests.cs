using Application.Common.Interfaces.Services;
using Application.Common.Settings;
using Domain.Models.Subscriptions;
using Xunit;

namespace ToolSnap.UnitTests;

/// <summary>Стан підписки й межі строків без бази. Їх перевіряє mutation testing (docs/testing.md).</summary>
public class SubscriptionRulesTests
{
    private static readonly DateTime Paid = new(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly SubscriptionSettings Rules = new() { Enforce = true, GraceDays = 30, AcceptOfflineActionsDays = 14 };

    private static SubscriptionStatus On(double days) => SubscriptionStatus.Compute(Rules, Paid, Paid.AddDays(days));

    [Theory]
    [InlineData(-1, SubscriptionState.Active)]
    [InlineData(0, SubscriptionState.Active)]
    [InlineData(0.01, SubscriptionState.Grace)]
    [InlineData(30, SubscriptionState.Grace)]
    [InlineData(30.01, SubscriptionState.Restricted)]
    public void The_state_follows_from_the_paid_date(double days, SubscriptionState expected)
    {
        var status = On(days);

        Assert.Equal((expected, Paid, Paid.AddDays(30)), (status.State, status.ActiveUntil, status.RestrictedFrom));
    }

    [Fact]
    public void Without_a_payment_there_is_only_the_demo_and_without_enforcement_everything_works()
    {
        Assert.Equal(new SubscriptionStatus(SubscriptionState.Demo, null, null), SubscriptionStatus.Compute(Rules, null, Paid));
        Assert.Equal(new SubscriptionStatus(SubscriptionState.Active, Paid, null),
            SubscriptionStatus.Compute(new SubscriptionSettings { Enforce = false }, Paid, Paid.AddYears(1)));
    }

    [Theory]
    [InlineData(29.9, 31, true)]
    [InlineData(29.9, 44, true)]
    [InlineData(29.9, 44.1, false)]
    [InlineData(30, 31, false)]
    [InlineData(35, 36, false)]
    public void A_late_action_is_accepted_only_if_done_before_the_restriction(double done, double received, bool accepted)
    {
        Assert.Equal(accepted, On(received).AcceptsLateAction(Rules, Paid.AddDays(done), Paid.AddDays(received)));
    }

    [Fact]
    public void Before_the_restriction_there_are_no_late_actions()
    {
        Assert.False(On(10).AcceptsLateAction(Rules, Paid, Paid.AddDays(10)));
    }

    [Theory]
    [InlineData(SubscriptionPeriod.Month, 7, 1)]
    [InlineData(SubscriptionPeriod.Quarter, 9, 1)]
    [InlineData(SubscriptionPeriod.Year, 6, 1)]
    public void A_payment_extends_the_current_period(SubscriptionPeriod period, int month, int day)
    {
        var company = Guid.NewGuid();
        var subscription = Subscription.New(company, Paid);
        var now = Paid.AddDays(-10);

        Assert.Equal(company, subscription.CompanyId);
        Assert.Equal(Paid, subscription.Extend(period, now));

        Assert.Equal((month, day), (subscription.ActiveUntil.Month, subscription.ActiveUntil.Day));
        Assert.Equal(period == SubscriptionPeriod.Year ? 2027 : 2026, subscription.ActiveUntil.Year);
        Assert.Equal(now, subscription.UpdatedAt);
    }

    [Fact]
    public void After_the_end_the_new_period_starts_from_the_payment()
    {
        var subscription = Subscription.New(Guid.NewGuid(), Paid);
        var now = Paid.AddDays(50);

        Assert.Equal(now, subscription.Extend(SubscriptionPeriod.Month, now));
        Assert.Equal(now.AddMonths(1), subscription.ActiveUntil);
    }

    [Fact]
    public void A_payment_counts_as_failed_until_the_provider_confirms_it()
    {
        var company = Guid.NewGuid();
        var payment = Payment.New(company, SubscriptionPeriod.Quarter, 800m, "UAH", "stub");
        Assert.Equal((company, SubscriptionPeriod.Quarter, 800m, "UAH", "stub", "failed", null, null, null),
            (payment.CompanyId, payment.Period, payment.Amount, payment.Currency, payment.Provider, payment.Status,
                payment.ExternalId, payment.PaidFrom, payment.PaidUntil));

        payment.MarkPaid("x-1", Paid, Paid.AddMonths(3));

        Assert.Equal(("paid", "x-1", Paid, Paid.AddMonths(3)),
            (payment.Status, payment.ExternalId, payment.PaidFrom, payment.PaidUntil));
    }
}
