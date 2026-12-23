using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Entities.VehicleAssignments.Commands;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("vehicle-assignments")]
    public class VehicleAssignmentsController(
        IVehicleOperationQueries queries,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<VehicleAssignmentDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehicleAssignmentDto>>> GetAll(
            [FromQuery(Name = "_start")] int? start,
            [FromQuery(Name = "_end")] int? end,
            CancellationToken cancellationToken)
        {
            int chunkFrom = 0, chunkTake = 0;
            var chunk = User.IsPrivileged() && Modules.Pagination.TryDatabaseChunk(
                HttpContext, "takenAt", true, out chunkFrom, out chunkTake);
            if (chunk || (User.IsPrivileged() && Modules.Pagination.IsRequested(start, end)))
            {
                var (skip, take) = chunk ? (chunkFrom, chunkTake) : Modules.Pagination.ToRange(start!.Value, end!.Value);
                var page = await queries.GetAssignmentsPageAsync(skip, take, cancellationToken);
                Modules.Pagination.SetContentRange(
                    Response, skip, page.Count, await queries.CountAssignmentsAsync(cancellationToken));
                return Ok(page.Select(VehicleAssignmentDto.FromDomain).ToList());
            }

            // Працівник бачить лише власні призначення.
            var items = User.IsPrivileged()
                ? await queries.GetAssignmentsAsync(cancellationToken)
                : await queries.GetAssignmentsByUserAsync(
                    new UserId(User.GetUserId() ?? Guid.Empty), cancellationToken);
            return Ok(items.Select(VehicleAssignmentDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleAssignmentDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleAssignmentDto>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var item = await queries.GetAssignmentByIdAsync(new VehicleAssignmentId(id), cancellationToken);

            return item.Match<ActionResult<VehicleAssignmentDto>>(
                entity => User.CanActFor(entity.UserId.Value) ? Ok(VehicleAssignmentDto.FromDomain(entity)) : NotFound(),
                () => NotFound());
        }

        [HttpGet("user/{userId:guid}")]
        [RequireSelf(Route = "userId")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<VehicleAssignmentDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehicleAssignmentDto>>> GetByUser(
            Guid userId,
            CancellationToken cancellationToken)
        {
            var items = await queries.GetAssignmentsByUserAsync(new UserId(userId), cancellationToken);
            return Ok(items.Select(VehicleAssignmentDto.FromDomain).ToList());
        }

        [HttpGet("vehicle/{vehicleId:guid}/active")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleAssignmentDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleAssignmentDto>> GetActive(
            Guid vehicleId,
            CancellationToken cancellationToken)
        {
            var item = await queries.GetActiveAssignmentAsync(new VehicleId(vehicleId), cancellationToken);

            return item.Match<ActionResult<VehicleAssignmentDto>>(
                entity => Ok(VehicleAssignmentDto.FromDomain(entity)),
                () => NotFound());
        }

        [HttpPost]
        [RequireSelf(Body = "UserId")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleAssignmentDto), StatusCodes.Status201Created)]
        public async Task<ActionResult<VehicleAssignmentDto>> Create(
            [FromBody] CreateVehicleAssignmentDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CreateVehicleAssignmentCommand
            {
                VehicleId = request.VehicleId,
                UserId = request.UserId,
                TakenLocationId = request.TakenLocationId,
                DueAt = request.DueAt,
                Evidence = request.Evidence.ToInput(User)
            }, cancellationToken);

            return result.Match<ActionResult<VehicleAssignmentDto>>(
                entity => CreatedAtAction(nameof(GetById), new { id = entity.Id.Value }, VehicleAssignmentDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/return")]
        [AllowWhenRestricted]
        [Authorize]
        [ProducesResponseType(typeof(VehicleAssignmentDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleAssignmentDto>> Return(
            Guid id,
            [FromBody] ReturnVehicleAssignmentDto request,
            CancellationToken cancellationToken)
        {
            // Повернути можна лише техніку, закріплену за собою.
            var current = await queries.GetAssignmentByIdAsync(new VehicleAssignmentId(id), cancellationToken);
            if (current.Match(a => !User.CanActFor(a.UserId.Value), () => false))
                return RequireSelfAttribute.Forbidden();

            var result = await sender.Send(new ReturnVehicleAssignmentCommand
            {
                Holder = User.IsPrivileged() ? null : User.GetUserId(),
                Id = id,
                ReturnedLocationId = request.ReturnedLocationId,
                Evidence = request.Evidence.ToInput(User)
            }, cancellationToken);

            return result.Match<ActionResult<VehicleAssignmentDto>>(
                entity => Ok(VehicleAssignmentDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/due")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(VehicleAssignmentDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleAssignmentDto>> SetDue(
            Guid id,
            [FromBody] SetVehicleAssignmentDueDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new SetVehicleAssignmentDueCommand
            {
                Id = id,
                DueAt = request.DueAt
            }, cancellationToken);

            return result.Match<ActionResult<VehicleAssignmentDto>>(
                entity => Ok(VehicleAssignmentDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }
    }
}
