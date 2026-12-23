using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Entities.VehicleMaintenances.Commands;
using Domain.Models.Vehicles;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("vehicle-maintenance")]
    public class VehicleMaintenanceController(
        IVehicleOperationQueries queries,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(IReadOnlyList<VehicleMaintenanceDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehicleMaintenanceDto>>> GetAll(CancellationToken cancellationToken)
        {
            var items = await queries.GetMaintenanceAsync(cancellationToken);
            return Ok(items.Select(VehicleMaintenanceDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(VehicleMaintenanceDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleMaintenanceDto>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var item = await queries.GetMaintenanceByIdAsync(new VehicleMaintenanceId(id), cancellationToken);

            return item.Match<ActionResult<VehicleMaintenanceDto>>(
                entity => Ok(VehicleMaintenanceDto.FromDomain(entity)),
                () => NotFound());
        }

        /// <summary>Поточне напрацювання: максимум із подій, на техніці не зберігається.</summary>
        [HttpGet("vehicle/{vehicleId:guid}/usage")]
        [Authorize]
        [ProducesResponseType(typeof(int?), StatusCodes.Status200OK)]
        public async Task<ActionResult<int?>> GetCurrentUsage(Guid vehicleId, CancellationToken cancellationToken)
            => Ok(await queries.GetCurrentUsageAsync(new VehicleId(vehicleId), cancellationToken));

        [HttpPost]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(VehicleMaintenanceDto), StatusCodes.Status201Created)]
        public async Task<ActionResult<VehicleMaintenanceDto>> Create(
            [FromBody] CreateVehicleMaintenanceDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CreateVehicleMaintenanceCommand
            {
                VehicleId = request.VehicleId,
                Kind = request.Kind,
                PerformedAt = request.PerformedAt,
                Cost = request.Cost,
                UsageAtEvent = request.UsageAtEvent,
                Note = request.Note,
                NextDueAt = request.NextDueAt,
                NextDueUsage = request.NextDueUsage,
                CreatedByUserId = User.GetUserId()
            }, cancellationToken);

            return result.Match<ActionResult<VehicleMaintenanceDto>>(
                entity => CreatedAtAction(nameof(GetById), new { id = entity.Id.Value }, VehicleMaintenanceDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPut("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(VehicleMaintenanceDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleMaintenanceDto>> Update(
            Guid id,
            [FromBody] UpdateVehicleMaintenanceDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new UpdateVehicleMaintenanceCommand
            {
                Id = id,
                Kind = request.Kind,
                PerformedAt = request.PerformedAt,
                Cost = request.Cost,
                UsageAtEvent = request.UsageAtEvent,
                Note = request.Note,
                NextDueAt = request.NextDueAt,
                NextDueUsage = request.NextDueUsage
            }, cancellationToken);

            return result.Match<ActionResult<VehicleMaintenanceDto>>(
                entity => Ok(VehicleMaintenanceDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(VehicleMaintenanceDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleMaintenanceDto>> Delete(Guid id, CancellationToken cancellationToken)
        {
            var result = await sender.Send(new DeleteVehicleMaintenanceCommand { Id = id }, cancellationToken);

            return result.Match<ActionResult<VehicleMaintenanceDto>>(
                entity => Ok(VehicleMaintenanceDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }
    }
}
