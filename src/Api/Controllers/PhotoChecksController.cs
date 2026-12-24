using Api.Security;
using Api.Services;
using Domain.Models.Evidence;
using Domain.Models.PhotoChecks;
using Domain.Models.Tools;
using Domain.Models.Users;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ToolSnap.Detection.Models;

namespace Api.Controllers;

/// <param name="Status"><c>waiting</c>, <c>clean</c>, <c>attention</c> або <c>unverified</c>.</param>
/// <param name="WaitReason"><c>queue</c>, <c>limit</c> або <c>unavailable</c>, доки перевірка чекає.</param>
/// <param name="PhotoSessionId">Фото дії; файли — <c>photos-for-detection/session/{id}/files</c>.</param>
/// <param name="PreviousSessionId">Попереднє фото того самого інструмента.</param>
/// <param name="SeenTool">Що розпізнано замість вибраного.</param>
/// <param name="Decision"><c>confirmed</c>, <c>rejected</c> або <c>null</c> — ще не вирішено.</param>
public record PhotoCheckDto(
    Guid Id, string SubjectType, Guid SubjectId, string Action, Guid ToolId, string? ToolTitle, string? SerialNumber,
    Guid UserId, string? UserName, Guid PhotoSessionId, Guid? PreviousSessionId, DateTime CreatedAt, string Status,
    string? WaitReason, DateTime? NextAttemptAt, bool Mismatch, string? SeenTool, bool Damaged, bool? Comparable,
    IReadOnlyList<ComparisonFinding> Findings, string? Decision, string? DecidedByName, DateTime? DecidedAt,
    string? DecisionNote);

public record DecidePhotoCheckDto(bool Confirmed, string? Note);

/// <summary>
/// Перевірки фото видач і повернень. Рішення адміністратора — лише відповідь на підказку ШІ: ні статусу
/// інструмента, ні боргу воно не змінює.
/// </summary>
[ApiController]
[Route("photo-checks")]
[Authorize(Policy = Policies.CompanyAdmin)]
public class PhotoChecksController(ApplicationDbContext context) : ControllerBase
{
    /// <param name="open"><c>true</c> — лише ті, що чекають на рішення.</param>
    /// <param name="cancellationToken">Скасування.</param>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PhotoCheckDto>>> Get(
        [FromQuery] bool open, CancellationToken cancellationToken)
    {
        var query = context.PhotoChecks.AsNoTracking();
        if (open)
            query = query.Where(x => x.Status == PhotoCheckStatuses.Attention && x.Decision == null);
        return Ok(await ToDtoAsync(await query.OrderByDescending(x => x.CreatedAt).Take(500)
            .ToListAsync(cancellationToken), cancellationToken));
    }

    [HttpPatch("{id:guid}/decide")]
    [ProducesResponseType(typeof(PhotoCheckDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PhotoCheckDto>> Decide(
        Guid id, [FromBody] DecidePhotoCheckDto request, CancellationToken cancellationToken)
    {
        if (request.Note?.Length > 1000) return BadRequest("Коментар задовгий.");
        var check = await context.PhotoChecks.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (check is null) return NotFound();
        if (check.Status != PhotoCheckStatuses.Attention) return Conflict("Ця перевірка не потребує рішення.");
        if (check.Decision is not null) return Conflict("Рішення щодо цього фото вже є.");

        var userId = User.GetUserId()!.Value;
        check.Decide(request.Confirmed, userId, request.Note);
        // Невідповідність має ще й позначку на самій дії: питання те саме, тож удруге не питаємо.
        if (check.Mismatch)
            foreach (var flag in await context.AttentionFlags.Where(f => f.SubjectType == check.SubjectType
                         && f.SubjectId == check.SubjectId && f.Action == check.Action && f.ReviewedAt == null
                         && (f.Code == AttentionCodes.WrongTool || f.Code == AttentionCodes.WrongModel))
                         .ToListAsync(cancellationToken))
                flag.Review(userId, check.DecisionNote);
        await context.SaveChangesAsync(cancellationToken);
        return Ok((await ToDtoAsync([check], cancellationToken))[0]);
    }

    private async Task<IReadOnlyList<PhotoCheckDto>> ToDtoAsync(
        IReadOnlyList<PhotoCheck> checks, CancellationToken cancellationToken)
    {
        var toolIds = checks.Select(x => new ToolId(x.ToolId)).Distinct().ToList();
        var tools = (await context.Tools.AsNoTracking().Where(t => toolIds.Contains(t.Id))
                .Select(t => new { t.Id, Title = t.Nickname ?? t.Model!.Title, t.SerialNumber })
                .ToListAsync(cancellationToken)).ToDictionary(t => t.Id.Value);
        var userIds = checks.SelectMany(x => new[] { x.UserId, x.DecidedByUserId }).OfType<Guid>().Distinct()
            .Select(x => new UserId(x)).ToList();
        var names = (await context.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName }).ToListAsync(cancellationToken))
            .ToDictionary(u => u.Id.Value, u => u.FullName);

        return checks.Select(x =>
        {
            tools.TryGetValue(x.ToolId, out var tool);
            return new PhotoCheckDto(x.Id, x.SubjectType, x.SubjectId, x.Action, x.ToolId, tool?.Title,
                tool?.SerialNumber, x.UserId, names.GetValueOrDefault(x.UserId), x.PhotoSessionId, x.PreviousSessionId,
                x.CreatedAt, x.Status, x.WaitReason, x.NextAttemptAt, x.Mismatch, x.SeenTool, x.Damaged, x.Comparable,
                PhotoCheckJob.Findings(x.Findings), x.Decision,
                x.DecidedByUserId is { } by ? names.GetValueOrDefault(by) : null, x.DecidedAt, x.DecisionNote);
        }).ToList();
    }
}
