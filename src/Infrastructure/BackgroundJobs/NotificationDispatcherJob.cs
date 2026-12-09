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
            var usersRepository = scope.ServiceProvider.GetRequiredService<IUsersRepository>();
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
                    else if (string.IsNullOrEmpty(user.FcmToken))
                        item.Postpone(now, NoDeviceDelay, "Пристрій ще не зареєстровано.");
                    else
                    {
                        var outcome = await push.SendPushAsync(
                            user.FcmToken, new PushMessage(item.Title, item.Body, item.Route), cancellationToken);

                        switch (outcome)
                        {
                            case PushOutcome.Delivered:
                                item.MarkSent(now);
                                delivered++;
                                await AfterDeliveryAsync(item, assignments, assignmentsRepository, cancellationToken);
                                break;
                            case PushOutcome.InvalidToken:
                                // Пристрій більше не існує: забуваємо його, нове значення
                                // застосунок надішле сам після наступного входу.
                                user.SetFcmToken(null);
                                await usersRepository.UpdateAsync(user, cancellationToken);
                                item.Skip("Ідентифікатор пристрою недійсний і видалений.");
                                break;
                            case PushOutcome.NotConfigured:
                                item.Postpone(now, NotConfiguredDelay, "Firebase не налаштовано.");
                                break;
                            default:
                                item.MarkRetry(now, "Тимчасова помилка Firebase.");
                                break;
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
