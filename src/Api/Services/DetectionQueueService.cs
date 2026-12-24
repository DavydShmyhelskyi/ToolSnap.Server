using Application.Common.Localization;
using System.Security.Claims;
using System.Text.Json;
using Api.Security;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Settings;
using Domain.Models.Detection;
using Domain.Models.PhotoSessions;
using Domain.Models.Users;
using Microsoft.AspNetCore.Mvc;

namespace Api.Services;

/// <summary>
/// API-бік черги розпізнавання: постановка з денним лімітом, очікування результату для
/// сумісності й читання статусу. Сам виклик Gemini робить <c>DetectionJobProcessor</c>.
/// </summary>
public class DetectionQueueService(
    IDetectionJobs jobs,
    IDetectionLimits limits,
    IPhotoForDetectionQueries photos,
    ICurrentTenant tenant,
    DetectionSettings settings,
    NotificationSettings notificationSettings,
    ILogger<DetectionQueueService> logger)
{
    public const string LimitMessage = "Денний ліміт розпізнавань вичерпано. Оберіть інструмент вручну.";

    private static readonly TimeSpan PollEvery = TimeSpan.FromMilliseconds(500);

    public async Task<IActionResult> EnqueueAndWaitAsync(Guid sessionId, ClaimsPrincipal user,
        CancellationToken cancellationToken, int? waitSeconds = null)
    {
        if (user.GetUserId() is not { } userId)
            return new UnauthorizedResult();

        var session = new PhotoSessionId(sessionId);
        var job = await jobs.GetBySessionAsync(session, cancellationToken);
        if (job is null)
        {
            // Як і раніше: сесії без фото (чи чужої компанії) — 404, і ліміт не витрачається.
            if ((await photos.GetByPhotoSessionIdAsync(session, cancellationToken)).Count == 0)
                return new NotFoundObjectResult(new DetectionRefusal("У сесії немає фото."));

            var limit = await limits.EffectiveAsync(tenant.CompanyId, cancellationToken);
            job = await jobs.AddWithinLimitAsync(DetectionJob.New(new UserId(userId), session, DateTime.UtcNow),
                tenant.CompanyId, StartOfToday(), limit, cancellationToken);
            if (job is null)
            {
                logger.LogInformation("Денний ліміт розпізнавань компанії {CompanyId} вичерпано ({Limit}).",
                    tenant.CompanyId, limit);
                return new ObjectResult(new DetectionRefusal(LimitMessage, DailyLimit: limit))
                { StatusCode = StatusCodes.Status429TooManyRequests };
            }
        }

        var wait = Math.Clamp(waitSeconds ?? settings.WaitSeconds, 0, Math.Max(0, settings.WaitSeconds));
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(wait);
        var current = await jobs.ReadAsync(job.Id, cancellationToken) ?? job;
        while (!current.IsFinished && DateTime.UtcNow < deadline)
        {
            await Task.Delay(PollEvery, cancellationToken);
            current = await jobs.ReadAsync(job.Id, cancellationToken) ?? current;
        }

        if (!current.IsFinished)
            return new AcceptedResult($"/detection-jobs/{current.Id}", new { jobId = current.Id, status = current.Status });

        if (current.Status == DetectionJobStatuses.Succeeded)
        {
            await MarkSeenByOwnerAsync(current, userId, cancellationToken);
            return new OkObjectResult(SuccessBody(current));
        }

        if (current.Status == DetectionJobStatuses.Cancelled)
            return new ConflictObjectResult(new DetectionRefusal("Розпізнавання скасовано.", current.Id));

        // Старий застосунок показує загальне повідомлення; «немає фото» було 404.
        return current.Error == "У сесії немає фото."
            ? new NotFoundObjectResult(new DetectionRefusal(current.Error ?? "", current.Id))
            : new ObjectResult(new DetectionRefusal($"Розпізнавання не вдалося: {current.Error}", current.Id))
            { StatusCode = StatusCodes.Status500InternalServerError };
    }

    /// <summary>Займає місце в денному ліміті для одного порівняння фото.</summary>
    /// <returns><c>false</c> — ліміт вичерпано.</returns>
    public async Task<bool> ReserveCallAsync(Guid subjectId, CancellationToken cancellationToken) =>
        await jobs.ReserveCallAsync(() => { }, subjectId, tenant.CompanyId, DateTime.UtcNow, StartOfToday(),
            await limits.EffectiveAsync(tenant.CompanyId, cancellationToken), cancellationToken);

    public Task RefundCallAsync(Guid subjectId, CancellationToken cancellationToken) =>
        jobs.RefundCallAsync(subjectId, cancellationToken);

    /// <summary>
    /// «Результат отримано» скасовує push, тому позначку ставить лише власник завдання:
    /// перегляд адміністратором не повинен лишати працівника без сповіщення.
    /// </summary>
    private Task MarkSeenByOwnerAsync(DetectionJob job, Guid readerId, CancellationToken cancellationToken)
        => job.UserId.Value == readerId
            ? jobs.MarkSeenAsync(job.Id, DateTime.UtcNow, cancellationToken)
            : Task.CompletedTask;

    /// <summary>
    /// Скасування власником завдання (лише своє, у своїй компанії; чуже — 404). Ідемпотентне:
    /// повторне скасування чи скасування завершеного — 200 без змін результату. Ще не надісланий
    /// push «результат готовий» скасовується разом із завданням.
    /// </summary>
    public async Task<IActionResult> CancelAsync(Guid id, ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var job = await jobs.ReadAsync(id, cancellationToken);
        if (job is null || user.GetUserId() != job.UserId.Value)
            return new NotFoundResult();

        var cancelledNow = await jobs.CancelAsync(id, DateTime.UtcNow, cancellationToken);
        var current = await jobs.ReadAsync(id, cancellationToken) ?? job;
        if (cancelledNow)
            logger.LogInformation("Розпізнавання {JobId} скасовано власником.", id);
        return new OkObjectResult(new { id = current.Id, status = current.Status, cancelled = cancelledNow });
    }

    /// <summary>Статус і результат; чужий <c>jobId</c> (інша компанія чи інший працівник) — 404.</summary>
    public async Task<IActionResult> GetAsync(Guid id, ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var job = await jobs.ReadAsync(id, cancellationToken);
        if (job is null || (!user.IsPrivileged() && user.GetUserId() != job.UserId.Value))
            return new NotFoundResult();

        if (job.Status == DetectionJobStatuses.Succeeded && user.GetUserId() is { } readerId)
            await MarkSeenByOwnerAsync(job, readerId, cancellationToken);

        using var result = job.Result is null ? null : JsonDocument.Parse(job.Result);
        return new OkObjectResult(new
        {
            id = job.Id,
            photoSessionId = job.PhotoSessionId.Value,
            status = job.Status,
            detections = result?.RootElement.TryGetProperty("detections", out var d) == true ? d.Clone() : (JsonElement?)null,
            detection = result?.RootElement.TryGetProperty("detection", out var raw) == true ? raw.GetString() : null,
            error = job.Error,
            createdAt = job.CreatedAt,
            finishedAt = job.FinishedAt
        });
    }

    private static object SuccessBody(DetectionJob job)
    {
        using var result = JsonDocument.Parse(job.Result!);
        return new
        {
            detections = result.RootElement.GetProperty("detections").Clone(),
            detection = result.RootElement.GetProperty("detection").GetString(),
            jobId = job.Id
        };
    }

    /// <summary>Початок поточної доби в поясі сповіщень (Europe/Kyiv), у UTC.</summary>
    private DateTime StartOfToday()
    {
        var zone = NotificationTime.Resolve(notificationSettings.TimeZone);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone);
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localNow.Date, DateTimeKind.Unspecified), zone);
    }
}

/// <summary>Відмова розпізнавання: крім коду й параметрів — завдання та денний ліміт.</summary>
public record DetectionRefusal(string Error, Guid? JobId = null, int? DailyLimit = null)
{
    public string Code => ErrorCodes.OfMessage(Error)?.Code ?? "detection_failed";

    public IReadOnlyDictionary<string, string> Params =>
        ErrorCodes.OfMessage(Error)?.Params ?? new Dictionary<string, string>();

    public string Message => Error;
}
