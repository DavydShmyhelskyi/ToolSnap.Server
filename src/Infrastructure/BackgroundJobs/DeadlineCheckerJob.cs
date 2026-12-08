using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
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
            var usersQueries = scope.ServiceProvider.GetRequiredService<IUsersQueries>();
            var repository = scope.ServiceProvider.GetRequiredService<IToolAssignmentsRepository>();
            var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();

            var threshold = DateTime.UtcNow.Add(ReminderLeadTime);
            var dueSoon = await assignmentQueries.GetDueSoonWithoutReminderAsync(threshold, cancellationToken);

            var sent = 0;
            foreach (var assignment in dueSoon)
            {
                // Невдача з одним нагадуванням не зупиняє решту; непозначене
                // спробуємо ще раз на наступному проході.
                try
                {
                    var userOpt = await usersQueries.GetByIdAsync(assignment.UserId, cancellationToken);
                    var delivered = await userOpt.MatchAsync(
                        user => notifications.SendPushAsync(
                            user.FcmToken,
                            "Tool return deadline approaching",
                            $"Please return the tool assigned on {assignment.TakenAt:d}. " +
                            $"Due in ~{(int)(assignment.DueAt!.Value - DateTime.UtcNow).TotalMinutes} minutes.",
                            cancellationToken),
                        () => Task.FromResult(false));

                    if (!delivered) continue;

                    assignment.MarkReminderSent();
                    await repository.UpdateAsync(assignment, cancellationToken);
                    sent++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Deadline reminder failed for assignment {AssignmentId}.", assignment.Id);
                }
            }

            if (sent > 0)
                logger.LogInformation("Sent {Count} deadline reminder(s).", sent);
        }
    }
}
