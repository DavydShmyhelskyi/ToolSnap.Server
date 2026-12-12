using Api.DTOs;
using Api.Security;
using Api.Services;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Common.Settings;
using Application.Entities.Sync;
using Application.Entities.Sync.Commands;
using Domain.Models.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers
{
    /// <summary>
    /// Один запит телефона: спершу виконується його черга дій, потім повертається
    /// все, що змінилося після його позначки.
    /// </summary>
    [ApiController]
    [Route("sync")]
    public class SyncController(
        ISender sender,
        ISyncQueries queries,
        ISyncActionRepository actions,
        IFileStorage fileStorage,
        SyncSnapshotBuilder snapshot,
        ICurrentTenant tenant,
        ISubscriptionAccess subscription,
        IModuleAccess modules,
        SubscriptionSettings subscriptionSettings,
        IDamageReports damage,
        Infrastructure.Persistence.ApplicationDbContext context) : ControllerBase
    {
        private const int MaxActions = 50;
        private const long MaxBody = 40 * 1024 * 1024;

        [HttpPost]
        [Authorize]
        [AllowWhenRestricted]
        [RequestSizeLimit(MaxBody)]
        [ProducesResponseType(typeof(SyncResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<SyncResponseDto>> Sync(
            [FromBody] SyncRequestDto request,
            CancellationToken cancellationToken)
        {
            if (!TryRead(request.Actions, out var phoneActions, out var problem))
                return BadRequest(problem);

            var results = new List<SyncActionResult>();
            foreach (var action in phoneActions)
                results.Add(await sender.Send(new ApplySyncActionCommand { Action = action }, cancellationToken));

            // Позначку беремо до читання: те, що зміниться під час нього, прийде ще раз.
            var cursor = await queries.CurrentCursorAsync(cancellationToken);
            // Позначка старша за межу очищення журналу: змін уже не добрати, шлемо все.
            var since = request.Cursor is { } given && given > await queries.PurgedThroughAsync(cancellationToken)
                ? given
                : (long?)null;
            var changes = since is { } from
                ? await queries.ChangesSinceAsync(from, tenant.CompanyId, cancellationToken)
                : null;

            var (changed, deleted) = await snapshot.BuildAsync(
                new UserId(User.GetUserId()!.Value), changes, cancellationToken);

            // Репорти й контури невеликі, тому щоразу приходять повним набором.
            var me = User.GetUserId()!.Value;
            var reports = (await damage.OpenAsync(cancellationToken))
                .Concat((await damage.ListAsync(me, false, cancellationToken)).Take(100))
                .DistinctBy(r => r.Id).Select(DamageReportDto.FromDomain).ToList();
            changed = changed with { DamageReports = reports };
            var contourSet = await ContoursController.SetAsync(context, cancellationToken);

            var company = tenant.CompanyId;
            var policy = await context.CompanyEditPolicies.AsNoTracking()
                .FirstOrDefaultAsync(x => x.CompanyId == company, cancellationToken)
                ?? new Domain.Models.EditPolicy.CompanyEditPolicy { CompanyId = company };

            var status = await subscription.GetAsync(tenant.CompanyId, cancellationToken);
            return Ok(new SyncResponseDto(cursor, since is null, results, changed, deleted,
                SubscriptionDto.From(status, subscriptionSettings,
                    await modules.EnabledAsync(tenant.CompanyId, cancellationToken)), contourSet,
                new EditPolicyDto(policy.MaxDays, policy.CloseWorkingDay, policy.CloseHour)));
        }

        /// <summary>Черга вимкненого пристрою: приймається на перегляд, не виконується.</summary>
        [HttpPost("review")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimits.Login)]
        [RequestSizeLimit(MaxBody)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> Review(
            [FromBody] SyncReviewRequestDto request,
            CancellationToken cancellationToken)
        {
            if (!TryRead(request.Actions, out var phoneActions, out var problem))
                return BadRequest(problem);

            var accepted = await sender.Send(new RecordSyncReviewCommand
            {
                RefreshToken = request.RefreshToken,
                Actions = phoneActions
            }, cancellationToken);

            return accepted ? NoContent() : Unauthorized();
        }

        [HttpGet("problems")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(IReadOnlyList<SyncProblemDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<SyncProblemDto>>> GetProblems(CancellationToken cancellationToken)
        {
            var problems = await queries.ProblemsAsync(cancellationToken);
            return Ok(problems.Select(SyncProblemDto.FromDomain).ToList());
        }

        [HttpPatch("problems/{id:guid}/resolve")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Resolve(Guid id, CancellationToken cancellationToken)
        {
            var action = await actions.FindOwnAsync(id, cancellationToken);
            if (action is null) return NotFound();

            action.Resolve();
            await actions.UpdateAsync(action, cancellationToken);
            return NoContent();
        }

        [HttpGet("problems/{id:guid}/file")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetFile(Guid id, CancellationToken cancellationToken)
        {
            var action = await queries.FindActionAsync(id, cancellationToken);
            if (action?.File is not { } file) return NotFound();

            var content = await fileStorage.ReadAsync(file.StorageKey, cancellationToken);
            return File(content, file.ContentType, file.OriginalName);
        }

        private static bool TryRead(
            IReadOnlyList<SyncActionDto>? source,
            out List<PhoneAction> result,
            out string? problem)
        {
            result = [];
            problem = null;
            if (source is null) return true;

            if (source.Count > MaxActions)
            {
                problem = $"Не більше {MaxActions} дій за один запит.";
                return false;
            }

            if (source.Any(a => a is null || a.Id == Guid.Empty || string.IsNullOrWhiteSpace(a.Type)))
            {
                problem = "Кожна дія повинна мати ідентифікатор і тип.";
                return false;
            }

            try
            {
                result = source.Select(a => a.ToAction()).ToList();
                foreach (var file in result.SelectMany(a => a.Files))
                {
                    if (ImageFiles.Check(file.Content.AsSpan(0, Math.Min(12, file.Content.Length)), file.Content.Length)
                        is { } fileProblem)
                    {
                        problem = fileProblem;
                        return false;
                    }
                }

                return true;
            }
            catch (Exception ex) when (ex is FormatException or ArgumentNullException)
            {
                problem = "Файл дії пошкоджено.";
                return false;
            }
        }
    }
}
