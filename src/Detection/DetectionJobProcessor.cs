using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Common.Localization;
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
/// Працює в сервісі розпізнавання, а з <c>BackgroundJobs:InProcess=true</c> — і в API (той самий
/// клас і ті самі налаштування <c>Detection:*</c>, тож поведінка однакова).
/// Одночасно — до <c>MaxConcurrency</c> завдань у процесі й до <c>MaxConcurrencyPerCompany</c>
/// від однієї компанії на всі процеси; повільне завдання не затримує захоплення інших.
/// </summary>
public class DetectionJobProcessor : BackgroundService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IServiceScopeFactory scopeFactory;
    private readonly DetectionSettings settings;
    private readonly ILogger<DetectionJobProcessor> logger;

    public DetectionJobProcessor(IServiceScopeFactory scopeFactory, DetectionSettings settings,
        ILogger<DetectionJobProcessor> logger)
    {
        // Хибне значення має зупинити запуск, а не тихо працювати інакше.
        if (settings.Validate() is { } error)
            throw new InvalidOperationException(error);
        this.scopeFactory = scopeFactory;
        this.settings = settings;
        this.logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var pause = TimeSpan.FromSeconds(Math.Max(1, settings.PollSeconds));
        var running = new List<Task>();
        while (!stoppingToken.IsCancellationRequested)
        {
            foreach (var done in running.Where(x => x.IsCompleted).ToList())
            {
                if (done.Exception is { } failure)
                    logger.LogError(failure, "Збій обробки завдання розпізнавання.");
                running.Remove(done);
            }

            // Вільні місця беруться одразу, не чекаючи, поки завершаться завдання в роботі.
            if (running.Count < settings.MaxConcurrency)
            {
                try
                {
                    running.AddRange(await StartAsync(settings.MaxConcurrency - running.Count, stoppingToken));
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Збій черги розпізнавання.");
                }
            }

            // Пауза до наступної перевірки черги або раніше — щойно звільниться місце.
            await Task.WhenAny(running.Append(Task.Delay(pause, stoppingToken)));
        }

        // Зупинка: завдання в роботі переривають Gemini й повертаються в чергу.
        try
        {
            await Task.WhenAll(running);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Збій обробки завдання розпізнавання під час зупинки.");
        }
    }

    /// <param name="at">Час захоплення (тести зсувають годинник); завершення рахується від нього
    /// плюс справжня тривалість обробки.</param>
    /// <returns>Скільки завдань оброблено за прохід.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken, DateTime? at = null)
    {
        var started = await StartAsync(settings.MaxConcurrency, cancellationToken, at);
        await Task.WhenAll(started);
        return started.Count;
    }

    /// <summary>Захоплює до <paramref name="take"/> завдань і запускає їх обробку, не чекаючи кінця.</summary>
    private async Task<IReadOnlyList<Task>> StartAsync(int take, CancellationToken cancellationToken, DateTime? at = null)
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
                now, take, settings.EffectivePerCompany, TimeSpan.FromMinutes(settings.LeaseMinutes),
                cancellationToken);
        }

        return claimed.Select(job => ProcessAsync(job.Id, job.CompanyId, Clock, cancellationToken)).ToList();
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
            ["JobId"] = jobId,
            ["CompanyId"] = companyId,
            ["Attempt"] = job.Attempts
        });
        var started = DateTime.UtcNow;

        // Поки йде робота (фото, промпт, Gemini), сторож кожні HeartbeatSeconds подовжує оренду
        // (heartbeat) і цим же запитом перевіряє в базі, чи завдання досі наше: скасоване власником
        // чи перехоплене іншим обробником — запит до Gemini переривається, а не дочікується.
        // Перевірка в базі — бо скасування приходить з API, можливо з іншого процесу.
        var ownerCancelled = false;
        var lostLease = false;
        using var work = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var watchStop = new CancellationTokenSource();
        var watcher = WatchForCancelAsync();

        try
        {
            var mediator = scope.ServiceProvider.GetRequiredService<ISender>();
            // Стільки разів завдання вже захоплювали, і щоразу процес зникав, не зберігши підсумку.
            if (job.Attempts > DetectionJob.MaxAttempts)
                throw new InvalidOperationException("Обробку кілька разів перервано.");

            var photos = (await mediator.Send(
                    new GetPhotoFilesBySessionCommand { PhotoSessionId = job.PhotoSessionId.Value }, work.Token))
                .Match(files => files, _ => (IReadOnlyList<(string FileName, byte[] Content)>)[]);

            if (photos.Count == 0)
            {
                job.Fail(DetectionJob.NoPhotosError, clock());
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
        catch (HttpRequestException ex) when ((int?)ex.StatusCode is >= 400 and < 500 and not 408)
        {
            // Погане фото чи ключ: повтор дасть ту саму відмову й лише затримає вибір вручну.
            job.Fail($"ШІ відхилив запит ({(int)ex.StatusCode!}).", clock());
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
        catch (OperationCanceledException) when (lostLease)
        {
            // Оренду перехопив інший обробник (наша вважалась простроченою): результат зберігає він.
            logger.LogWarning("Завдання вже обробляє інший обробник — запит до Gemini перервано.");
            return;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Зупинка сервісу: завдання повертається в чергу, і ця спроба не зараховується.
            await ReleaseAsync(jobs, job.Id, job.Attempts, clock());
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
            if (job.Status == DetectionJobStatuses.Succeeded && job.ResultSeenAt is null && !job.IsVerification)
            {
                var texts = NotificationTexts.DetectionReady(await scope.ServiceProvider
                    .GetRequiredService<IUserLanguage>().OfAsync(job.UserId, cancellationToken));
                // Крок 7: push «результат готовий» — у тій самій транзакції, що й результат.
                // Затримка — від справжнього завершення: інакше після довгої відповіді Gemini
                // push був би «на часі» одразу й міг випередити опитування з відкритого екрана.
                await outbox.EnqueueNotBeforeAsync(
                    job.UserId, OutboxKinds.DetectionReady, ReadyDedupKey(job.Id), job.Id,
                    texts.Title, texts.Body,
                    ReadyRoute(job.Id), job.FinishedAt!.Value + ReadyPushDelay, cancellationToken);
            }
        }, cancellationToken);
        if (!saved)
        {
            logger.LogInformation("Завдання скасовано під час обробки або його перехопив інший обробник — результат відкинуто.");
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
                    var watchJobs = watchScope.ServiceProvider.GetRequiredService<IDetectionJobs>();
                    if (!await watchJobs.ExtendLeaseAsync(jobId, job.Attempts,
                            clock() + TimeSpan.FromMinutes(settings.LeaseMinutes), watchStop.Token))
                    {
                        var current = await watchJobs.ReadAsync(jobId, watchStop.Token);
                        if (current?.Status == DetectionJobStatuses.Processing)
                            lostLease = true;
                        else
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
                    logger.LogWarning(ex, "Не вдалося подовжити оренду розпізнавання; обробка триває.");
                }
            }
        }
    }

    /// <summary>Повертає перерване зупинкою завдання в чергу; не вдалось — його підбере оренда.</summary>
    private async Task ReleaseAsync(IDetectionJobs jobs, Guid jobId, int attempt, DateTime now)
    {
        try
        {
            // Токен зупинки вже скасовано — даємо базі кілька секунд окремо.
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await jobs.ReleaseAsync(jobId, attempt, now, timeout.Token);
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
