using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Domain.Models.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.BackgroundJobs
{
    /// <summary>
    /// Розбирає чергу сповіщень: надсилає, повторює невдалі з наростаючою паузою, забуває
    /// недійсні ідентифікатори пристроїв.
    /// </summary>
    public class NotificationDispatcherJob(
        IServiceScopeFactory scopeFactory,
        ILogger<NotificationDispatcherJob> logger) : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan NoDeviceDelay = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan NotConfiguredDelay = TimeSpan.FromMinutes(10);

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
                    logger.LogError(ex, "Unhandled error in notification dispatcher.");
                }

                await Task.Delay(Interval, stoppingToken);
            }
        }

        /// <returns>Скільки сповіщень доставлено за цей прохід.</returns>
        public async Task<int> RunAsync(CancellationToken cancellationToken, DateTime? at = null)
        {
            using var scope = scopeFactory.CreateScope();
            // Системне завдання: черга спільна для всіх компаній.
            scope.ServiceProvider.GetRequiredService<ITenantControl>().DisableIsolation();

            var outbox = scope.ServiceProvider.GetRequiredService<INotificationOutbox>();
            var users = scope.ServiceProvider.GetRequiredService<IUsersQueries>();
            var devices = scope.ServiceProvider.GetRequiredService<IUserDevicesRepository>();
            var assignments = scope.ServiceProvider.GetRequiredService<IToolAssignmentQueries>();
            var assignmentsRepository = scope.ServiceProvider.GetRequiredService<IToolAssignmentsRepository>();
            var push = scope.ServiceProvider.GetRequiredService<INotificationService>();

            var delivered = 0;
            var now = at ?? DateTime.UtcNow;
            foreach (var item in await outbox.DueAsync(now, 50, cancellationToken))
            {
                try
                {
                    var user = (await users.GetByIdAsync(item.UserId, cancellationToken))
                        .MatchUnsafe(u => u, () => null);

                    if (user is null || !user.IsActive)
                        item.Skip("Користувача немає або його вимкнено.");
                    else
                    {
                        // Усі активні пристрої користувача: сесія діє й не вимкнена.
                        var targets = await devices.ActiveAsync(user.Id, now, cancellationToken);
                        if (targets.Count == 0)
                        {
                            item.Postpone(now, NoDeviceDelay, "Пристрій ще не зареєстровано.");
                        }
                        else
                        {
                            var message = new PushMessage(item.Title, item.Body, item.Route);
                            var outcomes = new List<PushOutcome>();
                            foreach (var device in targets)
                            {
                                var outcome = await push.SendPushAsync(device.FcmToken, message, cancellationToken);
                                outcomes.Add(outcome);
                                // Пристрій більше не існує: забуваємо його, нове значення
                                // застосунок надішле сам після наступного входу.
                                if (outcome == PushOutcome.InvalidToken)
                                    await devices.RemoveAsync(device.Id, cancellationToken);
                            }

                            if (outcomes.Contains(PushOutcome.Delivered))
                            {
                                item.MarkSent(now);
                                delivered++;
                                await AfterDeliveryAsync(item, assignments, assignmentsRepository, cancellationToken);
                            }
                            else if (outcomes.Contains(PushOutcome.Retry))
                                item.MarkRetry(now, "Тимчасова помилка Firebase.");
                            else if (outcomes.Contains(PushOutcome.NotConfigured))
                                item.Postpone(now, NotConfiguredDelay, "Firebase не налаштовано.");
                            else
                                item.Skip("Ідентифікатори пристроїв недійсні й видалені.");
                        }
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Сповіщення {Id} не оброблено.", item.Id);
                    item.MarkRetry(now, ex.GetType().Name);
                }

                await outbox.SaveAsync(cancellationToken);
            }

            return delivered;
        }

        /// <summary>Нагадування про термін позначається надісланим лише після доставки.</summary>
        private static async Task AfterDeliveryAsync(
            NotificationOutboxItem item,
            IToolAssignmentQueries assignments,
            IToolAssignmentsRepository repository,
            CancellationToken cancellationToken)
        {
            if (item.Kind != "deadline" || item.ReferenceId is not { } id)
                return;

            var assignment = (await assignments.GetByIdAsync(
                    new Domain.Models.ToolAssignments.ToolAssignmentId(id), cancellationToken))
                .MatchUnsafe(a => a, () => null);
            if (assignment is null) return;

            assignment.MarkReminderSent();
            await repository.UpdateAsync(assignment, cancellationToken);
        }
    }
}
