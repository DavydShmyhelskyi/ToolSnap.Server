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
    /// недійсні ідентифікатори пристроїв. Записи захоплюються з орендою (<c>SKIP LOCKED</c>),
    /// тож кілька екземплярів сервісу не надсилають те саме двічі.
    /// </summary>
    public class NotificationDispatcherJob(
        IServiceScopeFactory scopeFactory,
        ILogger<NotificationDispatcherJob> logger) : BackgroundService
    {
        // Push «результат готовий» має прийти приблизно за 10 с після розпізнавання, тож прохід
        // частий: запит захоплення дешевий (той самий інтервал, що в окремого сервісу).
        private static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(5);

        /// <summary>Скільки запис належить одному екземпляру, перш ніж його зможе взяти інший.</summary>
        public static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);

        /// <summary>Пауза між проходами; окремий сервіс бере її з <c>Worker:PollSeconds</c>.</summary>
        public TimeSpan Interval { get; init; } = DefaultInterval;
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
            var push = scope.ServiceProvider.GetRequiredService<INotificationService>();
            var detectionJobs = scope.ServiceProvider.GetRequiredService<IDetectionJobs>();

            var delivered = 0;
            var now = at ?? DateTime.UtcNow;
            foreach (var item in await outbox.ClaimDueAsync(now, 50, Lease, cancellationToken))
            {
                try
                {
                    var user = (await users.GetByIdAsync(item.UserId, cancellationToken))
                        .MatchUnsafe(u => u, () => null);

                    if (user is null || !user.IsActive)
                        item.Skip("Користувача немає або його вимкнено.");
                    else if (item.Kind == OutboxKinds.DetectionReady && item.ReferenceId is { } jobId
                             && (await detectionJobs.ReadAsync(jobId, cancellationToken)) is not
                                 { ResultSeenAt: null, Status: Domain.Models.Detection.DetectionJobStatuses.Succeeded })
                        // Клієнт уже забрав результат опитуванням, завдання скасовано чи його немає —
                        // push не потрібен.
                        item.Skip("Результат розпізнавання вже забрано.");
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
    }
}
