using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Repositories;
using Application.Common.Settings;
using Application.Entities.PhotoSessions.Commands;
using Domain.Models.Detection;
using Domain.Models.Notifications;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ToolSnap.Detection.Models;

namespace ToolSnap.Detection;

/// <summary>
/// Розбирає чергу <c>detection_jobs</c>: захоплює завдання (<c>SKIP LOCKED</c> з орендою), читає
/// фото, бере результат із кешу або викликає Gemini поза транзакцією, зберігає результат.
/// Працює в сервісі розпізнавання, а з <c>BackgroundJobs:InProcess=true</c> — і в API.
/// </summary>
public class DetectionJobProcessor(
    IServiceScopeFactory scopeFactory,
    DetectionSettings settings,
    ILogger<DetectionJobProcessor> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var pause = TimeSpan.FromSeconds(Math.Max(1, settings.PollSeconds));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Збій черги розпізнавання.");
            }

            await Task.Delay(pause, stoppingToken);
        }
    }

    /// <param name="at">Час захоплення (тести зсувають годинник); завершення рахується від нього
    /// плюс справжня тривалість обробки.</param>
    /// <returns>Скільки завдань оброблено за прохід.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken, DateTime? at = null)
    {
        var now = at ?? DateTime.UtcNow;
        // Годинник завершення: мить захоплення + скільки реально минуло (без at — просто UtcNow).
        var shift = now - DateTime.UtcNow;
        DateTime Clock() => DateTime.UtcNow + shift;
        IReadOnlyList<DetectionJob> claimed;
        using (var scope = scopeFactory.CreateScope())
        {
            // Захоплення — системне: черга спільна для всіх компаній.
            scope.ServiceProvider.GetRequiredService<ITenantControl>().DisableIsolation();
            claimed = await scope.ServiceProvider.GetRequiredService<IDetectionJobs>().ClaimAsync(
                now, Math.Max(1, settings.MaxConcurrency), TimeSpan.FromMinutes(settings.LeaseMinutes),
                cancellationToken);
        }

        // Не більше MaxConcurrency одночасних викликів Gemini: стільки й захоплено.
        await Task.WhenAll(claimed.Select(job => ProcessAsync(job.Id, job.CompanyId, Clock, cancellationToken)));
        return claimed.Count;
    }

    private async Task ProcessAsync(Guid jobId, Guid companyId, Func<DateTime> clock, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        // Компанія — явно із завдання, не з HTTP: промпт і фото лише цієї компанії.
        scope.ServiceProvider.GetRequiredService<ITenantControl>().UseCompany(companyId);
        var jobs = scope.ServiceProvider.GetRequiredService<IDetectionJobs>();
        var job = await jobs.GetAsync(jobId, cancellationToken);
        // Скасоване між захопленням і початком обробки — Gemini не викликаємо.
        if (job is null || job.Status != DetectionJobStatuses.Processing) return;

        using var logScope = logger.BeginScope(new Dictionary<string, object>
        {
            ["JobId"] = jobId, ["CompanyId"] = companyId, ["Attempt"] = job.Attempts
        });
        var started = DateTime.UtcNow;

        // Поки йде робота (фото, промпт, Gemini), сторож кожні HeartbeatSeconds перевіряє в базі,
        // чи завдання не скасували: тоді запит до Gemini переривається, а не дочікується.
        // Перевірка статусу в базі — бо скасування приходить з API, можливо з іншого процесу.
        var ownerCancelled = false;
        using var work = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var watchStop = new CancellationTokenSource();
        var watcher = WatchForCancelAsync();

        try
        {
            var mediator = scope.ServiceProvider.GetRequiredService<ISender>();
            var photos = (await mediator.Send(
                    new GetPhotoFilesBySessionCommand { PhotoSessionId = job.PhotoSessionId.Value }, work.Token))
                .Match(files => files, _ => (IReadOnlyList<(string FileName, byte[] Content)>)[]);

            if (photos.Count == 0)
            {
                job.Fail("У сесії немає фото.", clock());
            }
            else
            {
                var gemini = scope.ServiceProvider.GetRequiredService<GeminiService>();
                var prompt = await scope.ServiceProvider.GetRequiredService<DetectionPromptBuilder>()
                    .BuildDetectionPromptAsync(work.Token);
                var hash = CacheKey(photos, prompt, settings.PromptVersion, gemini.ModelName);
                job.RememberImagesHash(hash);

                var cached = await jobs.FindCachedResultAsync(hash, job.Id, work.Token);
                if (cached is not null)
                {
                    job.Succeed(cached, clock());
                    logger.LogInformation("Результат узято з кешу.");
                }
                else
                {
                    var result = await gemini.DetectAsync(photos, prompt, work.Token);
                    job.Succeed(ResultJson(result), clock());
                }
            }
        }
        catch (GeminiRateLimitedException ex)
        {
            job.Retry(ex.Message, clock(), ex.RetryAfter ?? TimeSpan.FromSeconds(30));
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("API key", StringComparison.Ordinal))
        {
            // Ключ не задано: повтор не допоможе, застосунок перейде на ручний вибір.
            job.Fail("Розпізнавання не налаштовано.", clock());
        }
        catch (OperationCanceledException) when (ownerCancelled)
        {
            // Статус cancelled уже поставило скасування; результату немає, push немає.
            // Це не збій моделі: спроба не повторюється.
            logger.LogInformation("Розпізнавання скасовано власником — запит до Gemini перервано.");
            return;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Зупинка сервісу: завдання повертається в чергу, і ця спроба не зараховується.
            await ReleaseAsync(jobs, job.Id, clock());
            return;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // Мережа, 5xx, таймаут — тимчасове: повтор з наростаючою паузою, потім dead.
            job.Retry(ex.GetType().Name, clock());
        }
        finally
        {
            await watchStop.CancelAsync();
            await watcher;
        }

        var outbox = scope.ServiceProvider.GetRequiredService<INotificationOutbox>();
        // Результат і push зберігаються, лише якщо завдання тим часом не скасували.
        var saved = await jobs.SaveIfStillProcessingAsync(job, async () =>
        {
            if (job.Status == DetectionJobStatuses.Succeeded && job.ResultSeenAt is null)
                // Крок 7: push «результат готовий» — у тій самій транзакції, що й результат.
                // Затримка — від справжнього завершення: інакше після довгої відповіді Gemini
                // push був би «на часі» одразу й міг випередити опитування з відкритого екрана.
                await outbox.EnqueueNotBeforeAsync(
                    job.UserId, OutboxKinds.DetectionReady, ReadyDedupKey(job.Id), job.Id,
                    "Розпізнавання готове", "Перевірте знайдені інструменти й підтвердіть дію.",
                    ReadyRoute(job.Id), job.FinishedAt!.Value + ReadyPushDelay, cancellationToken);
        }, cancellationToken);
        if (!saved)
        {
            logger.LogInformation("Завдання скасовано під час обробки — результат відкинуто.");
            return;
        }

        logger.LogInformation("Завдання {Status} за {Ms} мс.", job.Status,
            (int)(DateTime.UtcNow - started).TotalMilliseconds);

        async Task WatchForCancelAsync()
        {
            var period = TimeSpan.FromSeconds(Math.Max(1, settings.HeartbeatSeconds));
            while (!watchStop.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(period, watchStop.Token);
                    // Окремий контекст бази: основний зайнятий обробкою.
                    using var watchScope = scopeFactory.CreateScope();
                    watchScope.ServiceProvider.GetRequiredService<ITenantControl>().UseCompany(companyId);
                    if (!await watchScope.ServiceProvider.GetRequiredService<IDetectionJobs>()
                            .IsProcessingAsync(jobId, watchStop.Token))
                    {
                        ownerCancelled = true;
                        await work.CancelAsync();
                        return;
                    }
                }
                catch (OperationCanceledException) when (watchStop.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    // База недоступна — спробуємо на наступному кроці; обробка триває.
                    logger.LogWarning(ex, "Не вдалося перевірити, чи розпізнавання не скасовано.");
                }
            }
        }
    }

    /// <summary>Повертає перерване зупинкою завдання в чергу; не вдалось — його підбере оренда.</summary>
    private async Task ReleaseAsync(IDetectionJobs jobs, Guid jobId, DateTime now)
    {
        try
        {
            // Токен зупинки вже скасовано — даємо базі кілька секунд окремо.
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await jobs.ReleaseAsync(jobId, now, timeout.Token);
            logger.LogInformation("Зупинка сервісу — розпізнавання перервано й повернуто в чергу; спробу не зараховано.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Зупинка сервісу — розпізнавання перервано, але повернути в чергу не вдалося; його підбере інший обробник після оренди.");
        }
    }

    /// <summary>
    /// Push «результат готовий» іде не одразу: якщо екран відкритий, застосунок забере результат
    /// опитуванням раніше, і push не знадобиться.
    /// </summary>
    public static readonly TimeSpan ReadyPushDelay = TimeSpan.FromSeconds(10);

    public static string ReadyDedupKey(Guid jobId) => $"detection:{jobId}";

    /// <summary>Маршрут у застосунку: екран підтвердження цього завдання.</summary>
    public static string ReadyRoute(Guid jobId) => $"/detection/{jobId}";

    /// <summary>Формат результату v1: те саме, що й старий POST detect, плюс версія.</summary>
    public static string ResultJson(ToolDetectionResult result)
        => JsonSerializer.Serialize(new { v = DetectionJob.CurrentContractVersion, detections = result.Detections, detection = result.RawJson }, Json);

    /// <summary>Ключ кешу: фото + текст промпта (каталог компанії) + версія промпта + модель.</summary>
    public static string CacheKey(IReadOnlyList<(string FileName, byte[] Content)> photos, string prompt,
        int promptVersion, string model)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(Encoding.UTF8.GetBytes($"{model}\n{promptVersion}\n{prompt}\n"));
        foreach (var photo in photos)
            sha.AppendData(SHA256.HashData(photo.Content));
        return Convert.ToHexStringLower(sha.GetHashAndReset());
    }
}
