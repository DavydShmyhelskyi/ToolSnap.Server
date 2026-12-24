using Api.DTOs;
using Api.Security;
using Application.Common.Interfaces.Queries;
using Application.Common.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    /// <summary>
    /// Статистика по компанії, об'єктах і працівниках для панелі. Період — `from`/`to`
    /// (дати, `to` включно); без них — останні 30 днів. Лише власник і адміністратор.
    /// </summary>
    [ApiController]
    [Route("statistics")]
    [Authorize(Policy = Policies.CompanyAdmin)]
    [AllowWhenRestricted]
    public class StatisticsController(IStatisticsQueries queries) : ControllerBase
    {
        private const int MaxDays = 366;

        [HttpGet("company")]
        [ProducesResponseType(typeof(CompanyStatsDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<CompanyStatsDto>> Company(
            [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken)
        {
            if (Period(from, to) is not { } period) return BadRequest("Некоректний період.");
            return Ok(CompanyStatsDto.FromDomain(await queries.GetCompanyAsync(period, cancellationToken), period));
        }

        [HttpGet("locations")]
        [ProducesResponseType(typeof(IReadOnlyList<LocationStatsDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<LocationStatsDto>>> Locations(
            [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken)
        {
            if (Period(from, to) is not { } period) return BadRequest("Некоректний період.");
            var rows = await queries.GetLocationsAsync(period, cancellationToken);
            return Ok(rows.Select(LocationStatsDto.FromDomain).ToList());
        }

        [HttpGet("workers")]
        [ProducesResponseType(typeof(IReadOnlyList<WorkerStatsDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<WorkerStatsDto>>> Workers(
            [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken)
        {
            if (Period(from, to) is not { } period) return BadRequest("Некоректний період.");
            var rows = await queries.GetWorkersAsync(period, cancellationToken);
            return Ok(rows.Select(WorkerStatsDto.FromDomain).ToList());
        }

        [HttpGet("workers/{userId:guid}")]
        [ProducesResponseType(typeof(WorkerCardDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<WorkerCardDto>> Worker(
            Guid userId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken)
        {
            if (Period(from, to) is not { } period) return BadRequest("Некоректний період.");
            var card = await queries.GetWorkerAsync(userId, period, cancellationToken);
            return card is null
                ? NotFound()
                : Ok(new WorkerCardDto(
                    new StatsPeriodDto(period.From, period.To),
                    WorkerStatsDto.FromDomain(card.Worker),
                    card.PerDay.Select(d => new StatsDayDto(d.Day, d.Takes, d.Returns)).ToList()));
        }

        /// <summary>Стрічка подій для «Огляду»: останні видачі й повернення.</summary>
        [HttpGet("events")]
        [ProducesResponseType(typeof(IReadOnlyList<StatsEvent>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<StatsEvent>>> Events(
            CancellationToken cancellationToken, [FromQuery] int take = 8) =>
            Ok(await queries.GetEventsAsync(Math.Clamp(take, 1, 50), cancellationToken));

        /// <param name="zone">Пояс, у якому рахуються доби; типово UTC.</param>
        internal static StatsPeriod? Period(DateOnly? from, DateOnly? to, TimeZoneInfo? zone = null)
        {
            // Біля країв календаря доба «до» чи «після» вже не існує.
            if (from is { Year: < 2 or > 9998 } || to is { Year: < 2 or > 9998 }) return null;
            zone ??= TimeZoneInfo.Utc;
            var end = (to ?? NotificationTime.DayOf(DateTime.UtcNow, zone)).AddDays(1);
            var start = from ?? end.AddDays(-30);
            if (start >= end || end.DayNumber - start.DayNumber > MaxDays) return null;
            return new StatsPeriod(
                NotificationTime.StartOf(start, zone),
                NotificationTime.StartOf(end, zone));
        }
    }
}
