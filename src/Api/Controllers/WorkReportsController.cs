using Api.Modules.Errors;
using Api.DTOs;
using Api.Security;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Settings;
using Application.Entities.WorkReports.Commands;
using Domain.Models.Modules;
using Domain.Models.WorkReports;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    /// <summary>
    /// Фотозвіти. Створює звіт телефон через <c>POST /sync</c> (дія <c>report.create</c>);
    /// тут — стрічка для адміністрації, перегляд, фото, коментарі й рішення.
    /// Період — `from`/`to` (дати, `to` включно); без них — останні 30 днів.
    /// </summary>
    [ApiController]
    [Route("work-reports")]
    [Authorize]
    [RequireModule(ModuleNames.WorkReport)]
    public class WorkReportsController(
        ISender sender,
        IWorkReportQueries queries,
        IFileStorage fileStorage,
        NotificationSettings settings) : ControllerBase
    {
        // Доба — місцева, як у табелі: звіт о першій ночі належить новому дню.
        private TimeZoneInfo Zone => NotificationTime.Resolve(settings.TimeZone);

        [HttpGet]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(IReadOnlyList<WorkReportDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<WorkReportDto>>> List(
            [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
            [FromQuery] Guid? userId, [FromQuery] Guid? locationId, [FromQuery] string? status,
            CancellationToken cancellationToken)
        {
            if (StatisticsController.Period(from, to, Zone) is not { } period) return BadRequest("Некоректний період.");
            var reports = await queries.ListAsync(
                new WorkReportFilter(period.From, period.To, userId, locationId, status), cancellationToken);
            return Ok(reports.Select(WorkReportDto.FromDomain).ToList());
        }

        [HttpGet("my")]
        [ProducesResponseType(typeof(IReadOnlyList<WorkReportDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<WorkReportDto>>> My(
            [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken)
        {
            if (StatisticsController.Period(from, to, Zone) is not { } period) return BadRequest("Некоректний період.");
            var reports = await queries.ListAsync(
                new WorkReportFilter(period.From, period.To, User.GetUserId()), cancellationToken);
            return Ok(reports.Select(WorkReportDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(WorkReportDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<WorkReportDto>> Get(Guid id, CancellationToken cancellationToken)
        {
            var report = await Visible(id, cancellationToken);
            return report is null ? NotFound() : Ok(WorkReportDto.FromDomain(report));
        }

        /// <summary>Фото звіту; бачать автор і адміністрація компанії.</summary>
        [HttpGet("{id:guid}/photos/{photoId:guid}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Photo(Guid id, Guid photoId, CancellationToken cancellationToken)
        {
            var report = await Visible(id, cancellationToken);
            if (report is null || report.Photos.All(p => p.Id != photoId)) return NotFound();

            var photo = await queries.PhotoAsync(photoId, cancellationToken);
            if (photo?.File is null) return NotFound();

            var content = await fileStorage.ReadAsync(photo.File.StorageKey, cancellationToken);
            return File(content, photo.File.ContentType, photo.File.OriginalName);
        }

        /// <summary>«Прийнято» або «потрібні уточнення» (тоді пояснення обов'язкове).</summary>
        [HttpPatch("{id:guid}/review")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [AllowWhenRestricted]
        [ProducesResponseType(typeof(WorkReportDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<WorkReportDto>> Review(
            Guid id, [FromBody] ReviewWorkReportDto request, CancellationToken cancellationToken)
        {
            var result = await sender.Send(new ReviewWorkReportCommand
            {
                ReportId = id,
                ReviewerId = User.GetUserId()!.Value,
                Status = request.Status ?? "",
                Comment = request.Comment
            }, cancellationToken);
            return await Reply(id, result, cancellationToken);
        }

        [HttpPost("{id:guid}/comments")]
        [ProducesResponseType(typeof(WorkReportDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<WorkReportDto>> Comment(
            Guid id, [FromBody] CommentWorkReportDto request, CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CommentWorkReportCommand
            {
                ReportId = id,
                AuthorId = User.GetUserId()!.Value,
                Privileged = User.IsPrivileged(),
                Text = request.Text ?? ""
            }, cancellationToken);
            return await Reply(id, result, cancellationToken);
        }

        private async Task<WorkReport?> Visible(Guid id, CancellationToken cancellationToken)
        {
            var report = await queries.GetAsync(id, cancellationToken);
            // Чужий звіт для працівника — ніби його немає.
            return report is not null && User.CanActFor(report.UserId.Value) ? report : null;
        }

        private async Task<ActionResult<WorkReportDto>> Reply(
            Guid id, LanguageExt.Either<RuleViolationException, WorkReport> result, CancellationToken cancellationToken) =>
            await result.MatchAsync<ActionResult<WorkReportDto>>(
                async _ => Ok(WorkReportDto.FromDomain((await queries.GetAsync(id, cancellationToken))!)),
                error => error is RecordNotFoundException ? NotFound(ApiError.From(error)) : BadRequest(ApiError.From(error)));
    }
}
