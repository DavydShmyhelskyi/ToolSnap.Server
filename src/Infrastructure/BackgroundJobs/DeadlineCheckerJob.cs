using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Settings;
using Application.Common.Interfaces.Services;
using Application.Common.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.BackgroundJobs
{
    public class DeadlineCheckerJob(
        IServiceScopeFactory scopeFactory,
        ILogger<DeadlineCheckerJob> logger) : BackgroundService
    {
        private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan ReminderLeadTime = TimeSpan.FromHours(1);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            logger.LogInformation("Deadline checker job started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await RunAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Unhandled error in deadline checker job.");
                }

                await Task.Delay(CheckInterval, stoppingToken);
            }
        }

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            using var scope = scopeFactory.CreateScope();

            // System job: reminders are scanned across ALL companies.
            scope.ServiceProvider
                .GetRequiredService<Application.Common.Interfaces.ITenantControl>()
                .DisableIsolation();

            var assignmentQueries = scope.ServiceProvider.GetRequiredService<IToolAssignmentQueries>();
            var outbox = scope.ServiceProvider.GetRequiredService<INotificationOutbox>();
            var zone = NotificationTime.Resolve(scope.ServiceProvider.GetRequiredService<NotificationSettings>().TimeZone);

            var threshold = DateTime.UtcNow.Add(ReminderLeadTime);
            var dueSoon = await assignmentQueries.GetDueSoonWithoutReminderAsync(threshold, cancellationToken);

            // Нагадування вважається надісланим у мить постановки в чергу (Transactional
            // Outbox, docs/services.md, рішення 1): позначка у видачі й запис у черзі
            // зберігаються одним SaveChanges. Доставку й повтори далі робить сервіс сповіщень.
            // Унікальний ключ не дає поставити те саме вдруге, навіть після перезапуску.
            var sent = 0;
            foreach (var assignment in dueSoon)
            {
                try
                {
                    assignment.MarkReminderSent();
                    var language = await scope.ServiceProvider.GetRequiredService<IUserLanguage>()
                        .OfAsync(assignment.UserId, cancellationToken);
                    // Час повернення — точний, а не «через N хв»: сповіщення може піти пізніше,
                    // ніж поставлене в чергу (повтори, немає пристрою), і відносне число застаріє.
                    if (await outbox.EnqueueAsync(
                            assignment.UserId,
                            "deadline",
                            $"deadline:{assignment.Id.Value:N}:{assignment.DueAt!.Value:yyyyMMddHHmm}:{assignment.UserId.Value:N}",
                            assignment.Id.Value,
                            NotificationTexts.DeadlineTitle(language),
                            DeadlineText(assignment.TakenAt, assignment.DueAt!.Value, zone, language),
                            "/return",
                            cancellationToken))
                        sent++;
                    else
                        // Запис уже в черзі (зокрема поставлений до цієї зміни, коли позначка
                        // ставилась лише після доставки) — лишається зберегти саму позначку,
                        // інакше видачу перевірятимуть кожні 5 хв.
                        await outbox.SaveAsync(cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Deadline reminder failed for assignment {AssignmentId}.", assignment.Id);
                    // Позначка цієї видачі лишилась незбереженою в контексті: наступний
                    // SaveChanges записав би її без запису в черзі. Зупиняємо прохід — контекст
                    // відкинеться разом з областю, а видачі перевіримо наступного разу.
                    break;
                }
            }

            if (sent > 0)
                logger.LogInformation("Queued {Count} deadline reminder(s).", sent);
        }

        /// <summary>«Повернути до 09.12.2026 21:30. Видано 09.12.2026 08:15.» у поясі <paramref name="zone"/>.</summary>
        public static string DeadlineText(
            DateTime takenAt, DateTime dueAt, TimeZoneInfo zone, string? language = null)
            => NotificationTexts.DeadlineBody(language,
                NotificationTime.FormatDateTime(dueAt, zone), NotificationTime.FormatDateTime(takenAt, zone));
    }
}
