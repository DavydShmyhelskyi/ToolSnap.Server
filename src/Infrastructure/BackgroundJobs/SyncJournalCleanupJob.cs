using Application.Common.Interfaces.Repositories;
using Application.Common.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.BackgroundJobs
{
    /// <summary>
    /// Раз на добу прибирає журнал змін старший за строк, на який телефон може лишатися
    /// офлайн (за замовчуванням 62 дні, трохи більше за 60-денну сесію). Телефон, що
    /// відстав далі, при наступній синхронізації отримає все заново.
    /// </summary>
    public class SyncJournalCleanupJob(
        IServiceScopeFactory scopeFactory,
        SyncSettings settings,
        ILogger<SyncJournalCleanupJob> logger) : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromHours(24);
        private static readonly TimeSpan FirstDelay = TimeSpan.FromMinutes(5);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Delay(FirstDelay, stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await RunAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Unhandled error in sync journal cleanup.");
                }

                await Task.Delay(Interval, stoppingToken);
            }
        }

        /// <returns>Скільки записів журналу видалено.</returns>
        public async Task<int> RunAsync(CancellationToken cancellationToken, DateTime? at = null)
        {
            using var scope = scopeFactory.CreateScope();
            var journal = scope.ServiceProvider.GetRequiredService<ISyncJournal>();
            var deleted = await journal.PurgeAsync(
                (at ?? DateTime.UtcNow).AddDays(-settings.JournalRetentionDays), cancellationToken);
            if (deleted > 0)
                logger.LogInformation("Очищено журнал синхронізації: {Count} записів.", deleted);
            return deleted;
        }
    }
}
