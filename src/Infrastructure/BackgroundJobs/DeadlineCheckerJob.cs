using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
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

            var threshold = DateTime.UtcNow.Add(ReminderLeadTime);
            var dueSoon = await assignmentQueries.GetDueSoonWithoutReminderAsync(threshold, cancellationToken);

            // Нагадування лише ставимо в чергу: надсилає, повторює й позначає як надіслане
            // розсилка. Унікальний ключ не дає поставити те саме вдруге, навіть після
            // перезапуску сервера.
            var sent = 0;
            foreach (var assignment in dueSoon)
            {
                try
                {
                    var minutes = (int)(assignment.DueAt!.Value - DateTime.UtcNow).TotalMinutes;
                    if (await outbox.EnqueueAsync(
                            assignment.UserId,
                            "deadline",
                            $"deadline:{assignment.Id.Value}",
                            assignment.Id.Value,
                            "Час повертати інструмент",
                            $"Видано {assignment.TakenAt:d}. Повернути протягом ~{minutes} хв.",
                            "/tools",
                            cancellationToken))
                        sent++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Deadline reminder failed for assignment {AssignmentId}.", assignment.Id);
                }
            }

            if (sent > 0)
                logger.LogInformation("Queued {Count} deadline reminder(s).", sent);
        }
    }
}
