using Domain.Models.Users;
using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Entities.FuelLogs.Commands;
using Domain.Models.Vehicles;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("fuel-logs")]
    public class FuelLogsController(
        IVehicleOperationQueries queries,
        IFileStorage fileStorage,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<FuelLogDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<FuelLogDto>>> GetAll(
            [FromQuery(Name = "_start")] int? start,
            [FromQuery(Name = "_end")] int? end,
            CancellationToken cancellationToken)
        {
            int chunkFrom = 0, chunkTake = 0;
            var chunk = User.IsPrivileged() && Modules.Pagination.TryDatabaseChunk(
                HttpContext, "fueledAt", true, out chunkFrom, out chunkTake);
            if (chunk || (User.IsPrivileged() && Modules.Pagination.IsRequested(start, end)))
            {
                var (skip, take) = chunk ? (chunkFrom, chunkTake) : Modules.Pagination.ToRange(start!.Value, end!.Value);
                var page = await queries.GetFuelLogsPageAsync(skip, take, cancellationToken);
                Modules.Pagination.SetContentRange(
                    Response, skip, page.Count, await queries.CountFuelLogsAsync(cancellationToken));
                return Ok(page.Select(FuelLogDto.FromDomain).ToList());
            }

            // Працівник бачить лише власні заправки.
            var items = User.IsPrivileged()
                ? await queries.GetFuelLogsAsync(cancellationToken)
                : await queries.GetFuelLogsByUserAsync(
                    new UserId(User.GetUserId() ?? Guid.Empty), cancellationToken);
            return Ok(items.Select(FuelLogDto.FromDomain).ToList());
        }

        /// <summary>Черга на підтвердження адміністратором.</summary>
        [HttpGet("pending")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(IReadOnlyList<FuelLogDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<FuelLogDto>>> GetPending(CancellationToken cancellationToken)
        {
            var items = await queries.GetPendingFuelLogsAsync(cancellationToken);
            return Ok(items.Select(FuelLogDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(FuelLogDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<FuelLogDto>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var item = await queries.GetFuelLogByIdAsync(new FuelLogId(id), cancellationToken);

            // Чужий запис для працівника «не існує» — так не видно навіть факту його наявності.
            return item.Match<ActionResult<FuelLogDto>>(
                entity => User.CanActFor(entity.UserId.Value)
                    ? Ok(FuelLogDto.FromDomain(entity))
                    : NotFound(),
                () => NotFound());
        }

        /// <summary>Фото чека: без нього підтверджувати заправку немає сенсу.</summary>
        [HttpGet("{id:guid}/receipt")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetReceipt(Guid id, CancellationToken cancellationToken)
        {
            var log = await queries.GetFuelLogByIdAsync(new FuelLogId(id), cancellationToken);

            if (log.IsNone)
                return NotFound();

            var entity = log.Match(l => l, () => throw new InvalidOperationException());

            if (entity.Receipt is null || !User.CanActFor(entity.UserId.Value))
                return NotFound();

            var content = await fileStorage.ReadAsync(entity.Receipt.StorageKey, cancellationToken);
            return File(content, entity.Receipt.ContentType, entity.Receipt.OriginalName);
        }

        /// <summary>Водій вносить заправку разом із фото чека (multipart).</summary>
        [HttpPost]
        [ImageUpload]
        [AllowWhenRestricted]
        [RequireSelf(Body = "UserId")]
        [Authorize]
        [Consumes("multipart/form-data")]
        [ProducesResponseType(typeof(FuelLogDto), StatusCodes.Status201Created)]
        public async Task<ActionResult<FuelLogDto>> Create(
            [FromForm] CreateFuelLogDto request,
            CancellationToken cancellationToken)
        {
            if (request.File is null || request.File.Length == 0)
                return BadRequest("Потрібне фото чека.");

            await using var stream = request.File.OpenReadStream();

            var result = await sender.Send(new CreateFuelLogCommand
            {
                VehicleId = request.VehicleId,
                UserId = request.UserId,
                FuelKind = request.FuelKind,
                Liters = request.Liters,
                Amount = request.Amount,
                UsageAtEvent = request.UsageAtEvent,
                FueledAt = request.FueledAt,
                Note = request.Note,
                OriginalName = request.File.FileName,
                ContentType = request.File.ContentType,
                FileStream = stream
            }, cancellationToken);

            return result.Match<ActionResult<FuelLogDto>>(
                entity => CreatedAtAction(nameof(GetById), new { id = entity.Id.Value }, FuelLogDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/approve")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(FuelLogDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<FuelLogDto>> Approve(
            Guid id,
            [FromBody] ReviewFuelLogDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new ApproveFuelLogCommand
            {
                Id = id,
                ApprovedByUserId = User.GetUserId()!.Value
            }, cancellationToken);

            return result.Match<ActionResult<FuelLogDto>>(
                entity => Ok(FuelLogDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/reject")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(FuelLogDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<FuelLogDto>> Reject(
            Guid id,
            [FromBody] ReviewFuelLogDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new RejectFuelLogCommand
            {
                Id = id,
                ApprovedByUserId = User.GetUserId()!.Value,
                Note = request.Note
            }, cancellationToken);

            return result.Match<ActionResult<FuelLogDto>>(
                entity => Ok(FuelLogDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }
    }
}
