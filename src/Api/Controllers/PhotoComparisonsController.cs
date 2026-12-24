using System.Text.Json;
using Api.Modules.Errors;
using Api.Security;
using Api.Services;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Services;
using Application.Common.Localization;
using Application.Common.Persistence;
using Domain.Models.Damage;
using Domain.Models.PhotoSessions;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ToolSnap.Detection;
using ToolSnap.Detection.Models;

namespace Api.Controllers;

public record ComparePhotosDto(Guid BeforeSessionId, Guid AfterSessionId);

public record PhotoComparisonDto(
    Guid BeforeSessionId, Guid AfterSessionId, DateTime CreatedAt, bool Comparable,
    IReadOnlyList<ComparisonFinding> Findings)
{
    public static PhotoComparisonDto FromDomain(PhotoComparison x) => new(
        x.BeforeSessionId, x.AfterSessionId, x.CreatedAt, x.Comparable,
        JsonSerializer.Deserialize<List<ComparisonFinding>>(x.Findings, JsonSerializerOptions.Web)!);
}

/// <summary>
/// Порівняння фото «до» і «після» в репорті про пошкодження. ШІ працює лише тоді, коли адміністратор
/// натиснув кнопку, і лише підказує: рішення й борг, як і раніше, за людиною. Окремо від
/// <see cref="DamageReportsController"/>, бо з обмеженою підпискою ШІ не працює.
/// </summary>
[ApiController]
[Route("damage-reports/{id:guid}/comparisons")]
[Authorize(Policy = Policies.CompanyAdmin)]
public class PhotoComparisonsController(
    IDamageReports reports,
    ApplicationDbContext context,
    IPhotoForDetectionQueries photos,
    IFileStorage storage,
    DetectionQueueService usage,
    GeminiService gemini,
    ILogger<PhotoComparisonsController> logger) : ControllerBase
{
    /// <summary>Стільки фото з кожного боку: далі відповідь дорожчає, а не точнішає.</summary>
    private const int PhotosPerSide = 3;

    private const int Attempts = 3;

    /// <summary>Порівняння, які ще чекають на ШІ: у базі їх немає, але ліміт вони вже займають.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, int> Waiting = new();

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PhotoComparisonDto>>> Get(Guid id, CancellationToken cancellationToken)
    {
        var rows = await context.PhotoComparisons.AsNoTracking()
            .Where(x => x.ReportId == id).OrderByDescending(x => x.CreatedAt).ToListAsync(cancellationToken);
        return Ok(rows.Select(PhotoComparisonDto.FromDomain).ToList());
    }

    [HttpPost]
    [ProducesResponseType(typeof(PhotoComparisonDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<PhotoComparisonDto>> Create(
        Guid id, [FromBody] ComparePhotosDto request, CancellationToken cancellationToken)
    {
        var details = await reports.DetailsAsync(id, cancellationToken);
        if (details is null) return NotFound();

        // Лише фото з цього ж репорту: інакше кнопкою можна було б порівнювати будь-які сесії.
        var allowed = details.Chain.SelectMany(c => new[] { c.TakePhotoSessionId, c.ReturnPhotoSessionId })
            .Append(details.Report.PhotoSessionId).OfType<Guid>().ToHashSet();
        if (request.BeforeSessionId == request.AfterSessionId
            || !allowed.Contains(request.BeforeSessionId) || !allowed.Contains(request.AfterSessionId))
            return BadRequest("Виберіть два різні знімки з цього репорту.");

        if (await FindAsync(id, request, cancellationToken) is { } known)
            return Ok(PhotoComparisonDto.FromDomain(known));

        // Ці самі фото вже порівняла перевірка видачі чи повернення: ліміту вдруге не витрачаємо.
        var check = await context.PhotoChecks.AsNoTracking().FirstOrDefaultAsync(
            x => x.PreviousSessionId == request.BeforeSessionId && x.PhotoSessionId == request.AfterSessionId
                 && x.Comparable != null, cancellationToken);
        if (check is not null)
            return Ok(new PhotoComparisonDto(request.BeforeSessionId, request.AfterSessionId,
                check.ComparedAt ?? check.CreatedAt, check.Comparable!.Value, PhotoCheckJob.Findings(check.Findings)));

        var before = await PhotosAsync(request.BeforeSessionId, cancellationToken);
        var after = await PhotosAsync(request.AfterSessionId, cancellationToken);
        if (before.Count == 0 || after.Count == 0) return BadRequest("Виберіть два різні знімки з цього репорту.");

        var company = details.Report.CompanyId;
        var waiting = Waiting.AddOrUpdate(company, 1, (_, n) => n + 1);
        try
        {
            return await CompareWithinLimitAsync(details.Report, request, before, after, waiting, cancellationToken);
        }
        finally
        {
            Waiting.AddOrUpdate(company, 0, (_, n) => n - 1);
        }
    }

    private async Task<ActionResult<PhotoComparisonDto>> CompareWithinLimitAsync(
        Domain.Models.Damage.DamageReport report, ComparePhotosDto request, List<(string, byte[])> before, List<(string, byte[])> after,
        int waiting, CancellationToken cancellationToken)
    {
        var id = report.Id;
        var (used, limit) = await usage.UsageAsync(cancellationToken);
        if (used + waiting > limit)
            return Refusal("Денний ліміт перевірок ШІ вичерпано.", StatusCodes.Status429TooManyRequests);

        PhotoComparisonResult result;
        try
        {
            result = await CompareAsync(before, after, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or GeminiRateLimitedException or JsonException
                                       or KeyNotFoundException or InvalidOperationException
                                   || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(ex, "Порівняння фото репорту {ReportId} не вдалося.", id);
            return Refusal("Порівняти фото не вдалося. Спробуйте пізніше.", StatusCodes.Status502BadGateway);
        }

        var row = new PhotoComparison
        {
            ReportId = id,
            CompanyId = report.CompanyId,
            BeforeSessionId = request.BeforeSessionId,
            AfterSessionId = request.AfterSessionId,
            RequestedByUserId = User.GetUserId()!.Value,
            Comparable = result.Comparable,
            Findings = JsonSerializer.Serialize(result.Findings, JsonSerializerOptions.Web)
        };
        context.PhotoComparisons.Add(row);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (UniqueViolation.Is(ex))
        {
            // Кнопку натиснули двічі: лишається перша відповідь.
            context.Entry(row).State = EntityState.Detached;
            row = (await FindAsync(id, request, cancellationToken))!;
        }

        return Ok(PhotoComparisonDto.FromDomain(row));
    }

    /// <summary>Перевантажений Gemini відповідає 5xx на мить: повторюємо самі, а не просимо натиснути ще раз.</summary>
    private async Task<PhotoComparisonResult> CompareAsync(
        List<(string, byte[])> before, List<(string, byte[])> after, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await gemini.CompareAsync(before, after, cancellationToken);
            }
            catch (HttpRequestException ex) when (attempt < Attempts && (int?)ex.StatusCode >= 500)
            {
                await Task.Delay(TimeSpan.FromSeconds(attempt), cancellationToken);
            }
        }
    }

    private Task<PhotoComparison?> FindAsync(Guid id, ComparePhotosDto request, CancellationToken cancellationToken) =>
        context.PhotoComparisons.AsNoTracking().FirstOrDefaultAsync(
            x => x.ReportId == id && x.BeforeSessionId == request.BeforeSessionId
                 && x.AfterSessionId == request.AfterSessionId, cancellationToken);

    private async Task<List<(string, byte[])>> PhotosAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var files = (await photos.GetByPhotoSessionIdAsync(new PhotoSessionId(sessionId), cancellationToken))
            .Select(p => p.File).Where(f => f is not null).Take(PhotosPerSide);
        var result = new List<(string, byte[])>();
        foreach (var file in files)
            result.Add((file!.OriginalName, await storage.ReadAsync(file.StorageKey, cancellationToken)));
        return result;
    }

    private ObjectResult Refusal(string message, int status) =>
        StatusCode(status, ApiError.From(message, status));
}
