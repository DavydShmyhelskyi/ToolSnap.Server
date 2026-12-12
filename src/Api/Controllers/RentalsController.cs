using Api.Modules.Errors;
using Api.DTOs;
using Api.Security;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Entities.Rentals.Commands;
using Domain.Models.Modules;
using Domain.Models.Rentals;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    /// <summary>
    /// Оренда інструменту клієнтам. Оформлює й закриває оренду адміністрація в панелі;
    /// видачу й приймання з фото робить і телефон через <c>POST /sync</c>.
    /// </summary>
    [ApiController]
    [Route("rentals")]
    [Authorize(Policy = Policies.CompanyAdmin)]
    [RequireModule(ModuleNames.ToolRental)]
    public class RentalsController(ISender sender, IRentalQueries queries, IFileStorage fileStorage) : ControllerBase
    {
        [HttpGet]
        [ProducesResponseType(typeof(IReadOnlyList<RentalDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<RentalDto>>> List(
            [FromQuery] string? status, CancellationToken cancellationToken)
        {
            var rentals = await queries.ListAsync(status, cancellationToken);
            return Ok(rentals.Select(r => RentalDto.FromDomain(r)).ToList());
        }

        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(RentalDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<RentalDto>> Get(Guid id, CancellationToken cancellationToken)
        {
            var rental = await queries.GetAsync(id, cancellationToken);
            return rental is null ? NotFound() : Ok(RentalDto.FromDomain(rental));
        }

        [HttpPost]
        [ProducesResponseType(typeof(RentalDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<RentalDto>> Create(
            [FromBody] CreateRentalDto request, CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CreateRentalCommand
            {
                RenterId = request.RenterId,
                CreatedBy = User.GetUserId()!.Value,
                StartsAt = request.StartsAt,
                DueAt = request.DueAt,
                Deposit = request.Deposit,
                Prepayment = request.Prepayment,
                Note = request.Note,
                Items = (request.Items ?? []).Select(i => new RentalItemRequest(i.ToolId, i.DailyPrice)).ToList()
            }, cancellationToken);

            return await result.MatchAsync<ActionResult<RentalDto>>(
                async rental => CreatedAtAction(nameof(Get), new { id = rental.Id },
                    RentalDto.FromDomain((await queries.GetAsync(rental.Id, cancellationToken))!)),
                Refuse);
        }

        /// <summary>Видача позиції клієнту з панелі (без фото; з фото — з телефона).</summary>
        [HttpPost("{id:guid}/items/{itemId:guid}/handover")]
        [ProducesResponseType(typeof(RentalDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<RentalDto>> HandOver(Guid id, Guid itemId, CancellationToken cancellationToken) =>
            await Reply(id, await sender.Send(new HandOverRentalItemCommand
            {
                ItemId = await ItemOf(id, itemId, cancellationToken), At = DateTime.UtcNow
            }, cancellationToken), cancellationToken);

        [HttpPost("{id:guid}/items/{itemId:guid}/return")]
        [AllowWhenRestricted]
        [ProducesResponseType(typeof(RentalDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<RentalDto>> Return(
            Guid id, Guid itemId, [FromBody] ReturnRentalItemDto request, CancellationToken cancellationToken) =>
            await Reply(id, await sender.Send(new ReturnRentalItemCommand
            {
                ItemId = await ItemOf(id, itemId, cancellationToken),
                At = DateTime.UtcNow,
                Damaged = request.Damaged,
                DamageNote = request.DamageNote
            }, cancellationToken), cancellationToken);

        /// <summary>Розрахунок і закриття. Сума за доби — на сервері; тут лише фактичні платежі.</summary>
        [HttpPost("{id:guid}/close")]
        [AllowWhenRestricted]
        [ProducesResponseType(typeof(RentalDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<RentalDto>> Close(
            Guid id, [FromBody] CloseRentalDto request, CancellationToken cancellationToken) =>
            await Reply(id, await sender.Send(new CloseRentalCommand
            {
                RentalId = id,
                ClosedBy = User.GetUserId()!.Value,
                FinalPayment = request.FinalPayment,
                DepositReturned = request.DepositReturned,
                Note = request.Note
            }, cancellationToken), cancellationToken);

        [HttpPost("{id:guid}/cancel")]
        [AllowWhenRestricted]
        [ProducesResponseType(typeof(RentalDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<RentalDto>> Cancel(Guid id, CancellationToken cancellationToken) =>
            await Reply(id, await sender.Send(new CancelRentalCommand { RentalId = id }, cancellationToken),
                cancellationToken);

        [HttpPost("{id:guid}/payments")]
        [AllowWhenRestricted]
        [ProducesResponseType(typeof(RentalDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<RentalDto>> Pay(
            Guid id, [FromBody] AddRentalPaymentDto request, CancellationToken cancellationToken) =>
            await Reply(id, await sender.Send(new AddRentalPaymentCommand
            {
                RentalId = id,
                RecordedBy = User.GetUserId()!.Value,
                Amount = request.Amount,
                Kind = request.Kind ?? "",
                Note = request.Note
            }, cancellationToken), cancellationToken);

        /// <summary>Фото стану: <c>handover</c> — при видачі, <c>return</c> — при поверненні.</summary>
        [HttpGet("{id:guid}/items/{itemId:guid}/photos/{kind}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Photo(Guid id, Guid itemId, string kind, CancellationToken cancellationToken)
        {
            var item = (await queries.GetAsync(id, cancellationToken))?.Items.FirstOrDefault(i => i.Id == itemId);
            var fileId = kind switch
            {
                "handover" => item?.HandedOverPhotoFileId,
                "return" => item?.ReturnedPhotoFileId,
                _ => null
            };
            if (fileId is null) return NotFound();

            var file = await queries.FileAsync(fileId, cancellationToken);
            if (file is null) return NotFound();
            return File(await fileStorage.ReadAsync(file.StorageKey, cancellationToken), file.ContentType, file.OriginalName);
        }

        [HttpGet("/statistics/rentals")]
        [AllowWhenRestricted]
        [ProducesResponseType(typeof(RentalStatsDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<RentalStatsDto>> Stats(
            [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken)
        {
            if (StatisticsController.Period(from, to) is not { } period) return BadRequest("Некоректний період.");
            var rentals = await queries.OverlappingAsync(period.From, period.To, cancellationToken);
            return Ok(Summarize(rentals, period.From, period.To, DateTime.UtcNow));
        }

        /// <summary>
        /// Дохід — за добами, що припали на період; завантаження — частка днів періоду,
        /// коли інструмент був в оренді. Отримано — платежі за період (без застав).
        /// </summary>
        internal static RentalStatsDto Summarize(IReadOnlyList<Rental> rentals, DateTime from, DateTime to, DateTime now)
        {
            var periodDays = Math.Max(1, (to - from).TotalDays);
            var end = now < to ? now : to;
            var tools = rentals
                .SelectMany(r => r.Items.Select(i => (Rental: r, Item: i)))
                .GroupBy(x => x.Item.ToolId.Value)
                .Select(group =>
                {
                    var days = 0;
                    decimal income = 0;
                    foreach (var (rental, item) in group)
                    {
                        var start = rental.StartsAt > from ? rental.StartsAt : from;
                        var stop = item.ReturnedAt ?? end;
                        if (stop > to) stop = to;
                        if (stop <= start) continue;
                        var inPeriod = Math.Max(1, (int)Math.Ceiling((stop - start).TotalDays));
                        days += inPeriod;
                        income += item.DailyPrice * inPeriod;
                    }

                    var tool = group.First().Item.Tool;
                    return new RentalToolStatsDto(group.Key, tool?.SerialNumber, tool?.Model?.Title, days,
                        Math.Min(1, days / periodDays), income);
                })
                .OrderByDescending(t => t.Income)
                .ToList();

            var received = rentals.SelectMany(r => r.Payments)
                .Where(p => p.PaidAt >= from && p.PaidAt < to
                            && p.Kind is RentalPaymentKinds.Prepayment or RentalPaymentKinds.Final)
                .Sum(p => p.Amount);

            return new RentalStatsDto(
                from, to,
                rentals.Count,
                rentals.Count(r => r.IsOpen),
                rentals.Count(r => r.IsOverdue(now)),
                tools.Sum(t => t.Income),
                received,
                tools);
        }

        // Позиція має належати саме цій оренді.
        private async Task<Guid> ItemOf(Guid rentalId, Guid itemId, CancellationToken cancellationToken) =>
            (await queries.GetAsync(rentalId, cancellationToken))?.Items.Any(i => i.Id == itemId) == true
                ? itemId
                : Guid.Empty;

        private async Task<ActionResult<RentalDto>> Reply(
            Guid id, LanguageExt.Either<RuleViolationException, Rental> result, CancellationToken cancellationToken) =>
            await result.MatchAsync<ActionResult<RentalDto>>(
                async _ => Ok(RentalDto.FromDomain((await queries.GetAsync(id, cancellationToken))!)),
                Refuse);

        private ActionResult<RentalDto> Refuse(RuleViolationException error) =>
            error is RecordNotFoundException ? NotFound(ApiError.From(error)) : BadRequest(ApiError.From(error));
    }

    /// <summary>Клієнти оренди (не користувачі системи).</summary>
    [ApiController]
    [Route("renters")]
    [Authorize(Policy = Policies.CompanyAdmin)]
    [RequireModule(ModuleNames.ToolRental)]
    public class RentersController(ISender sender, IRentalQueries queries) : ControllerBase
    {
        [HttpGet]
        [ProducesResponseType(typeof(IReadOnlyList<RenterDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<RenterDto>>> List(CancellationToken cancellationToken) =>
            Ok((await queries.RentersAsync(cancellationToken)).Select(RenterDto.FromDomain).ToList());

        [HttpPost]
        [ProducesResponseType(typeof(RenterDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<RenterDto>> Create(
            [FromBody] CreateRenterDto request, CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CreateRenterCommand
            {
                Name = request.Name ?? "", Phone = request.Phone, DocumentNote = request.DocumentNote
            }, cancellationToken);
            return result.Match<ActionResult<RenterDto>>(
                renter => Ok(RenterDto.FromDomain(renter)),
                error => BadRequest(ApiError.From(error)));
        }
    }
}
