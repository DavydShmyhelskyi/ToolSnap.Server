using Domain.Models.Vehicles;
using Application.Common.Interfaces;
using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Entities.VehicleStatuses.Commands;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("vehicle-statuses")]
    public class VehicleStatusesController(
        IVehicleStatusQueries queries,
        IDictionaryAccess access,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<VehicleStatusDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehicleStatusDto>>> GetAll(CancellationToken cancellationToken)
        {
            var items = await queries.GetAllAsync(cancellationToken);
            return Ok(items.Select(VehicleStatusDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleStatusDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleStatusDto>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var item = await queries.GetByIdAsync(new Domain.Models.Vehicles.VehicleStatusId(id), cancellationToken);

            return item.Match<ActionResult<VehicleStatusDto>>(
                entity => Ok(VehicleStatusDto.FromDomain(entity)),
                () => NotFound());
        }

        [HttpPost]
        [Authorize(Policy = Policies.AppDeveloper)]
        [ProducesResponseType(typeof(VehicleStatusDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<VehicleStatusDto>> Create(
            [FromBody] CreateVehicleDictionaryDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CreateVehicleStatusCommand
            {
                Title = request.Title
            }, cancellationToken);

            return result.Match<ActionResult<VehicleStatusDto>>(
                entity => CreatedAtAction(nameof(GetById), new { id = entity.Id.Value }, VehicleStatusDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPut("{id:guid}")]
        [Authorize(Policy = Policies.AppDeveloper)]
        [ProducesResponseType(typeof(VehicleStatusDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleStatusDto>> Update(
            Guid id,
            [FromBody] UpdateVehicleDictionaryDto request,
            CancellationToken cancellationToken)
        {
            var entryId = new VehicleStatusId(id);
            if (await access.CheckEditAsync<VehicleStatus>(
                    e => e.Id == entryId, null, cancellationToken) is { } refusal)
                return refusal.ToObjectResult();

            var result = await sender.Send(new UpdateVehicleStatusCommand
            {
                Id = id,
                Title = request.Title
            }, cancellationToken);

            return result.Match<ActionResult<VehicleStatusDto>>(
                entity => Ok(VehicleStatusDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Policy = Policies.AppDeveloper)]
        [ProducesResponseType(typeof(VehicleStatusDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleStatusDto>> Delete(Guid id, CancellationToken cancellationToken)
        {
            var entryId = new VehicleStatusId(id);
            if (await access.CheckEditAsync<VehicleStatus>(
                    e => e.Id == entryId, null, cancellationToken) is { } refusal)
                return refusal.ToObjectResult();

            var result = await sender.Send(new DeleteVehicleStatusCommand { Id = id }, cancellationToken);

            return result.Match<ActionResult<VehicleStatusDto>>(
                entity => Ok(VehicleStatusDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }
    }
}
