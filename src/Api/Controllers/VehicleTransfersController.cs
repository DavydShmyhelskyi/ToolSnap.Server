using Domain.Models.Users;
using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Entities.VehicleTransfers.Commands;
using Domain.Models.Vehicles;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("vehicle-transfers")]
    public class VehicleTransfersController(
        IVehicleOperationQueries queries,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<VehicleTransferDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehicleTransferDto>>> GetAll(
            [FromQuery(Name = "_start")] int? start,
            [FromQuery(Name = "_end")] int? end,
            CancellationToken cancellationToken)
        {
            if (User.IsPrivileged() && Modules.Pagination.IsRequested(start, end))
            {
                var (skip, take) = Modules.Pagination.ToRange(start!.Value, end!.Value);
                var page = await queries.GetTransfersPageAsync(skip, take, cancellationToken);
                Modules.Pagination.SetContentRange(
                    Response, skip, page.Count, await queries.CountTransfersAsync(cancellationToken));
                return Ok(page.Select(VehicleTransferDto.FromDomain).ToList());
            }

            // Працівник бачить лише передачі, де він відправник або отримувач.
            var items = User.IsPrivileged()
                ? await queries.GetTransfersAsync(cancellationToken)
                : await queries.GetTransfersForUserAsync(
                    new UserId(User.GetUserId() ?? Guid.Empty), cancellationToken);
            return Ok(items.Select(VehicleTransferDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleTransferDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleTransferDto>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var item = await queries.GetTransferByIdAsync(new VehicleTransferId(id), cancellationToken);

            // Передачу бачать лише її учасники та адміністратор.
            return item.Match<ActionResult<VehicleTransferDto>>(
                entity => User.CanActFor(entity.FromUserId.Value) || User.CanActFor(entity.ToUserId.Value)
                    ? Ok(VehicleTransferDto.FromDomain(entity))
                    : NotFound(),
                () => NotFound());
        }

        [HttpPost]
        [RequireSelf(Body = "FromUserId")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleTransferDto), StatusCodes.Status201Created)]
        public async Task<ActionResult<VehicleTransferDto>> Initiate(
            [FromBody] InitiateVehicleTransferDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new InitiateVehicleTransferCommand
            {
                VehicleId = request.VehicleId,
                FromUserId = request.FromUserId,
                ToUserId = request.ToUserId
            }, cancellationToken);

            return result.Match<ActionResult<VehicleTransferDto>>(
                entity => CreatedAtAction(nameof(GetById), new { id = entity.Id.Value }, VehicleTransferDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/accept")]
        [RequireSelf(Body = "ResponderUserId")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleTransferDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleTransferDto>> Accept(
            Guid id,
            [FromBody] RespondToVehicleTransferDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new AcceptVehicleTransferCommand
            {
                TransferId = id,
                ResponderUserId = request.ResponderUserId,
                Evidence = request.Evidence.ToInput(User)
            }, cancellationToken);

            return result.Match<ActionResult<VehicleTransferDto>>(
                entity => Ok(VehicleTransferDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/reject")]
        [AllowWhenRestricted]
        [RequireSelf(Body = "ResponderUserId")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleTransferDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleTransferDto>> Reject(
            Guid id,
            [FromBody] RespondToVehicleTransferDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new RejectVehicleTransferCommand
            {
                TransferId = id,
                ResponderUserId = request.ResponderUserId
            }, cancellationToken);

            return result.Match<ActionResult<VehicleTransferDto>>(
                entity => Ok(VehicleTransferDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/cancel")]
        [AllowWhenRestricted]
        [RequireSelf(Body = "InitiatorUserId")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleTransferDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleTransferDto>> Cancel(
            Guid id,
            [FromBody] CancelVehicleTransferDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CancelVehicleTransferCommand
            {
                TransferId = id,
                InitiatorUserId = request.InitiatorUserId
            }, cancellationToken);

            return result.Match<ActionResult<VehicleTransferDto>>(
                entity => Ok(VehicleTransferDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }
    }
}
