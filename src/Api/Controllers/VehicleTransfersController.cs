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
        public async Task<ActionResult<IReadOnlyList<VehicleTransferDto>>> GetAll(CancellationToken cancellationToken)
        {
            var items = await queries.GetTransfersAsync(cancellationToken);
            return Ok(items.Select(VehicleTransferDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleTransferDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleTransferDto>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var item = await queries.GetTransferByIdAsync(new VehicleTransferId(id), cancellationToken);

            return item.Match<ActionResult<VehicleTransferDto>>(
                entity => Ok(VehicleTransferDto.FromDomain(entity)),
                () => NotFound());
        }

        [HttpPost]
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
                ResponderUserId = request.ResponderUserId
            }, cancellationToken);

            return result.Match<ActionResult<VehicleTransferDto>>(
                entity => Ok(VehicleTransferDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/reject")]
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
