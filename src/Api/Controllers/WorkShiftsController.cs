using Api.Modules.Errors;
using Api.DTOs;
using Api.Security;
using Application.Common.EditPolicy;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Entities.WorkShifts.Commands;
using Domain.Models.Modules;
using Application.Common.Settings;
using Domain.Models.WorkTime;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    /// <summary>
    /// Робочий час. Позначки (почати/закінчити зміну, перерва) телефон шле через
    /// <c>POST /sync</c>; тут — табель, перегляд і виправлення адміністратором.
    /// Період — `from`/`to` (дати, `to` включно); без них — останні 30 днів.
    /// </summary>
    [ApiController]
    [Route("work-shifts")]
    [Authorize]
    [RequireModule(ModuleNames.WorkTime)]
    public class WorkShiftsController(
        ISender sender, IWorkShiftQueries queries, NotificationSettings settings, ICurrentTenant tenant) : ControllerBase
    {
        // Доба табеля — місцева: нічна зміна ділиться опівночі за годинником працівника.
        private TimeZoneInfo Zone => NotificationTime.Resolve(settings.TimeZone);

        [HttpGet]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(IReadOnlyList<WorkShiftDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<WorkShiftDto>>> List(
            [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
            [FromQuery] Guid? userId, [FromQuery] Guid? locationId,
            CancellationToken cancellationToken)
        {
            if (StatisticsController.Period(from, to, Zone) is not { } period) return BadRequest("Некоректний період.");
            var shifts = await queries.ListAsync(period.From, period.To, userId, locationId, cancellationToken);
            var policy = await queries.EditPolicyAsync(tenant.CompanyId, cancellationToken);
            return Ok(shifts.Select(s => WorkShiftDto.FromDomain(s) with
            {
                ReceivedLate = s.Source == WorkShiftSources.Phone
                               && s.CreatedAt > EditDeadline.For(s.StartedAt, policy, Zone)
            }).ToList());
        }

        /// <summary>Власні зміни працівника («Мій табель»).</summary>
        [HttpGet("my")]
        [ProducesResponseType(typeof(IReadOnlyList<WorkShiftDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<WorkShiftDto>>> My(
            [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken)
        {
            if (StatisticsController.Period(from, to, Zone) is not { } period) return BadRequest("Некоректний період.");
            var shifts = await queries.ListAsync(period.From, period.To, User.GetUserId(), null, cancellationToken);
            return Ok(shifts.Select(WorkShiftDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(WorkShiftDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<WorkShiftDto>> Get(Guid id, CancellationToken cancellationToken)
        {
            var shift = await queries.GetAsync(id, cancellationToken);
            // Чужа зміна для працівника — ніби її немає.
            if (shift is null || !User.CanActFor(shift.UserId.Value)) return NotFound();
            return Ok(WorkShiftDto.FromDomain(shift));
        }

        [HttpGet("{id:guid}/edits")]
        [ProducesResponseType(typeof(IReadOnlyList<WorkShiftEditDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<IReadOnlyList<WorkShiftEditDto>>> Edits(Guid id, CancellationToken cancellationToken)
        {
            var shift = await queries.GetAsync(id, cancellationToken);
            if (shift is null || !User.CanActFor(shift.UserId.Value)) return NotFound();
            var edits = await queries.EditsAsync(id, cancellationToken);
            return Ok(edits.Select(WorkShiftEditDto.FromDomain).ToList());
        }

        /// <summary>Виправити час (зокрема закрити забуту зміну). Причина обов'язкова й лишається в журналі.</summary>
        [HttpPatch("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [AllowWhenRestricted]
        [ProducesResponseType(typeof(WorkShiftDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<WorkShiftDto>> Correct(
            Guid id, [FromBody] CorrectWorkShiftDto request, CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CorrectWorkShiftCommand
            {
                ShiftId = id,
                EditedBy = User.GetUserId()!.Value,
                StartedAt = request.StartedAt,
                EndedAt = request.EndedAt,
                Reason = request.Reason ?? ""
            }, cancellationToken);

            return await result.MatchAsync<ActionResult<WorkShiftDto>>(
                async _ => Ok(WorkShiftDto.FromDomain((await queries.GetAsync(id, cancellationToken))!)),
                error => error is RecordNotFoundException ? NotFound(ApiError.From(error)) : BadRequest(ApiError.From(error)));
        }

        /// <summary>Табель за період: години по працівниках і днях.</summary>
        [HttpGet("/statistics/work-time")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [AllowWhenRestricted]
        [ProducesResponseType(typeof(WorkTimeStatsDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<WorkTimeStatsDto>> Stats(
            [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken)
        {
            if (StatisticsController.Period(from, to, Zone) is not { } period) return BadRequest("Некоректний період.");
            var shifts = await queries.ListAsync(period.From, period.To, null, null, cancellationToken);
            return Ok(Summarize(shifts, period.From, period.To, DateTime.UtcNow, Zone));
        }

        /// <summary>
        /// Хвилини рахуються лише в межах періоду й розкладаються по місцевих днях
        /// (<c>Notifications:TimeZone</c>), тож нічна зміна ділиться між двома днями.
        /// </summary>
        internal static WorkTimeStatsDto Summarize(
            IReadOnlyList<WorkShift> shifts, DateTime from, DateTime to, DateTime now, TimeZoneInfo zone)
        {
            var workers = shifts
                .GroupBy(s => s.UserId.Value)
                .Select(group =>
                {
                    var days = new SortedDictionary<DateOnly, double>();
                    foreach (var shift in group)
                        foreach (var (day, minutes) in SplitByDay(shift, from, to, now, zone))
                            days[day] = days.GetValueOrDefault(day) + minutes;

                    return new WorkTimeWorkerDto(
                        group.Key,
                        group.First().User?.FullName ?? "",
                        group.Count(),
                        (int)days.Values.Sum(),
                        group.Count(s => s.IsOpen),
                        group.Count(s => s.NeedsReview(now)),
                        days.Select(d => new WorkTimeDayDto(d.Key, (int)d.Value)).ToList());
                })
                .OrderBy(w => w.FullName)
                .ToList();

            return new WorkTimeStatsDto(
                from, to,
                workers.Sum(w => w.WorkedMinutes),
                shifts.Count,
                workers.Sum(w => w.NeedsReview),
                workers);
        }

        private static IEnumerable<(DateOnly Day, double Minutes)> SplitByDay(
            WorkShift shift, DateTime from, DateTime to, DateTime now, TimeZoneInfo zone)
        {
            var start = shift.StartedAt < from ? from : shift.StartedAt;
            var end = shift.EndedAt ?? now;
            if (end > to) end = to;

            for (var day = NotificationTime.DayOf(start, zone); NotificationTime.StartOf(day, zone) < end; day = day.AddDays(1))
            {
                var (midnight, next) = (NotificationTime.StartOf(day, zone), NotificationTime.StartOf(day.AddDays(1), zone));
                var dayStart = midnight < start ? start : midnight;
                var dayEnd = next > end ? end : next;
                var minutes = (dayEnd - dayStart).TotalMinutes;
                foreach (var pause in shift.Breaks)
                {
                    var pauseStart = pause.StartedAt < dayStart ? dayStart : pause.StartedAt;
                    var pauseEnd = (pause.EndedAt ?? end) > dayEnd ? dayEnd : pause.EndedAt ?? end;
                    if (pauseEnd > pauseStart) minutes -= (pauseEnd - pauseStart).TotalMinutes;
                }

                if (minutes > 0)
                    yield return (day, minutes);
            }
        }
    }
}
