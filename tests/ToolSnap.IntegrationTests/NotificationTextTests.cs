using Application.Common.Settings;
using Infrastructure.BackgroundJobs;
using Xunit;

namespace ToolSnap.IntegrationTests;

// Дати в текстах сповіщень: український формат і київський час, а не «12/09/2026» в UTC.
public sealed class NotificationTextTests
{
    private static readonly TimeZoneInfo Kyiv = NotificationTime.Resolve("Europe/Kyiv");

    [Fact]
    public void Kyiv_zone_is_found()
        => Assert.NotEqual(TimeZoneInfo.Utc, Kyiv);

    [Fact]
    public void Winter_time_is_utc_plus_two()
        => Assert.Equal("09.12.2026 20:30",
            NotificationTime.FormatDateTime(new DateTime(2026, 12, 9, 18, 30, 0, DateTimeKind.Utc), Kyiv));

    [Fact]
    public void Summer_time_is_utc_plus_three()
        => Assert.Equal("01.07.2026 20:30",
            NotificationTime.FormatDateTime(new DateTime(2026, 7, 1, 17, 30, 0, DateTimeKind.Utc), Kyiv));

    [Fact]
    public void Time_without_kind_is_treated_as_utc()
        => Assert.Equal("09.12.2026 20:30",
            NotificationTime.FormatDateTime(new DateTime(2026, 12, 9, 18, 30, 0, DateTimeKind.Unspecified), Kyiv));

    [Fact]
    public void Unknown_zone_falls_back_to_utc()
        => Assert.Equal(TimeZoneInfo.Utc, NotificationTime.Resolve("Nowhere/Nothing"));

    [Fact]
    public void Deadline_text_has_exact_local_times()
        => Assert.Equal("Повернути до 09.12.2026 21:30. Видано 09.12.2026 10:15.",
            DeadlineCheckerJob.DeadlineText(
                new DateTime(2026, 12, 9, 8, 15, 0, DateTimeKind.Utc),
                new DateTime(2026, 12, 9, 19, 30, 0, DateTimeKind.Utc),
                Kyiv));

    [Fact]
    public void Subscription_date_is_the_local_day()
    {
        // 22:30 UTC 31 грудня — у Києві вже 1 січня.
        var (_, body) = SubscriptionReminderJob.Text(new SubscriptionSettings(),
            new DateTime(2026, 12, 31, 22, 30, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 25, 0, 0, 0, DateTimeKind.Utc),
            Kyiv);

        Assert.Contains("Оплачено до 01.01.2027.", body);
    }
}
