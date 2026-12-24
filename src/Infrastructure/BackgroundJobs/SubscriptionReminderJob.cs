using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Settings;
using Application.Common.Interfaces.Services;
using Application.Common.Localization;
using Domain.Models.Roles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.BackgroundJobs
{
    /// <summary>
    /// Нагадує власнику компанії про кінець періоду: за 7 днів, далі кожні 3 дні, доки не оплачено
    /// (і в додатковий місяць, і після нього). Ключ у черзі — номер «слота», тож після
    /// перезапуску сервера те саме нагадування вдруге не з'являється.
    /// </summary>
    public class SubscriptionReminderJob(
        IServiceScopeFactory scopeFactory,
        ILogger<SubscriptionReminderJob> logger) : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await RunAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Unhandled error in subscription reminders.");
                }

                await Task.Delay(Interval, stoppingToken);
            }
        }

        /// <returns>Скільки нових нагадувань поставлено в чергу.</returns>
        public async Task<int> RunAsync(CancellationToken cancellationToken, DateTime? at = null)
        {
            using var scope = scopeFactory.CreateScope();
            scope.ServiceProvider.GetRequiredService<ITenantControl>().DisableIsolation();

            var settings = scope.ServiceProvider.GetRequiredService<SubscriptionSettings>();
            if (!settings.Enforce) return 0;

            var subscriptions = scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
            var users = scope.ServiceProvider.GetRequiredService<IUsersQueries>();
            var outbox = scope.ServiceProvider.GetRequiredService<INotificationOutbox>();
            var zone = NotificationTime.Resolve(scope.ServiceProvider.GetRequiredService<NotificationSettings>().TimeZone);

            var now = at ?? DateTime.UtcNow;
            var queued = 0;
            // Один раз на прохід, а не на кожну підписку.
            var owners = (await users.GetAllAsync(cancellationToken))
                .Where(u => u.IsActive && u.Role?.Title == RoleNames.Owner)
                .ToLookup(u => u.CompanyId);
            foreach (var subscription in await subscriptions.AllAsync(cancellationToken))
            {
                var first = subscription.ActiveUntil.AddDays(-settings.ReminderDaysBefore);
                if (now < first) continue;

                var slot = (int)((now - first).TotalDays / Math.Max(settings.ReminderEveryDays, 1));

                foreach (var owner in owners[subscription.CompanyId])
                {
                    var language = await scope.ServiceProvider.GetRequiredService<IUserLanguage>()
                        .OfAsync(owner.Id, cancellationToken);
                    var (title, body) = Text(settings, subscription.ActiveUntil, now, zone, language);
                    if (await outbox.EnqueueAsync(
                            owner.Id, "subscription",
                            $"subscription:{subscription.CompanyId:N}:{subscription.ActiveUntil:yyyyMMdd}:{slot}",
                            null, title, body, "/subscription", cancellationToken))
                        queued++;
                }
            }

            if (queued > 0)
                logger.LogInformation("Queued {Count} subscription reminder(s).", queued);
            return queued;
        }

        public static (string Title, string Body) Text(
            SubscriptionSettings settings, DateTime until, DateTime now, TimeZoneInfo zone, string? language = null)
        {
            var graceEnds = until.AddDays(settings.GraceDays);
            var english = NotificationTexts.IsEnglish(language);
            if (english)
                return now <= until
                    ? ("Your subscription ends soon",
                        $"Paid until {NotificationTime.FormatDate(until, zone)}. Renew to keep everything as is.")
                    : now <= graceEnds
                        ? ("Your subscription has ended",
                            $"Everything works fully for one more month, until {NotificationTime.FormatDate(graceEnds, zone)}. Then access will be limited.")
                        : ("Access is limited",
                            "The subscription is not paid. Viewing and returning tools work, new check-outs need payment.");
            if (now <= until)
                return ("Підписка скоро закінчується",
                    $"Оплачено до {NotificationTime.FormatDate(until, zone)}. Продовжіть, щоб нічого не змінилось.");
            if (now <= graceEnds)
                return ("Підписка закінчилась",
                    $"Ще місяць усе працює повністю — до {NotificationTime.FormatDate(graceEnds, zone)}. Потім доступ буде обмежено.");
            return ("Доступ обмежено",
                "Підписка не оплачена. Перегляд і повернення інструменту працюють, нові видачі — після оплати.");
        }
    }
}
