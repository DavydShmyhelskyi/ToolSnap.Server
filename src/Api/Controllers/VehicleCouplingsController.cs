using Api.DTOs;
using Api.Modules.Errors;
using Api.Security;
using Application.Common.Interfaces.Queries;
using Application.Entities.VehicleCouplings.Commands;
using Domain.Models.Vehicles;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("vehicle-couplings")]
    public class VehicleCouplingsController(
        IVehicleOperationQueries queries,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<VehicleCouplingDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehicleCouplingDto>>> GetAll(CancellationToken cancellationToken)
        {
            var items = await queries.GetCouplingsAsync(cancellationToken);
            return Ok(items.Select(VehicleCouplingDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleCouplingDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleCouplingDto>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var item = await queries.GetCouplingByIdAsync(new VehicleCouplingId(id), cancellationToken);

            return item.Match<ActionResult<VehicleCouplingDto>>(
                entity => Ok(VehicleCouplingDto.FromDomain(entity)),
                () => NotFound());
        }

        /// <summary>Активна зчіпка одиниці техніки (тягача або причепа).</summary>
        [HttpGet("vehicle/{vehicleId:guid}/active")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleCouplingDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleCouplingDto>> GetActive(
            Guid vehicleId,
            CancellationToken cancellationToken)
        {
            var item = await queries.GetActiveCouplingAsync(new VehicleId(vehicleId), cancellationToken);

            return item.Match<ActionResult<VehicleCouplingDto>>(
                entity => Ok(VehicleCouplingDto.FromDomain(entity)),
                () => NotFound());
        }

        [HttpPost]
        [Authorize]
        [ProducesResponseType(typeof(VehicleCouplingDto), StatusCodes.Status201Created)]
        public async Task<ActionResult<VehicleCouplingDto>> Couple(
            [FromBody] CoupleVehiclesDto request,
            CancellationToken cancellationToken)
        {
            if (!await CanCoupleAsync(new VehicleId(request.TractorVehicleId), cancellationToken))
                return NotTheHolder();

            var result = await sender.Send(new CoupleVehiclesCommand
            {
                TractorVehicleId = request.TractorVehicleId,
                TrailerVehicleId = request.TrailerVehicleId
            }, cancellationToken);

            return result.Match<ActionResult<VehicleCouplingDto>>(
                entity => CreatedAtAction(nameof(GetById), new { id = entity.Id.Value }, VehicleCouplingDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/uncouple")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleCouplingDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleCouplingDto>> Uncouple(Guid id, CancellationToken cancellationToken)
        {
            // Неіснуючу зчіпку відхилить сама команда.
            var coupling = await queries.GetCouplingByIdAsync(new VehicleCouplingId(id), cancellationToken);
            foreach (var entity in coupling)
                if (!await CanCoupleAsync(entity.TractorVehicleId, cancellationToken))
                    return NotTheHolder();

            var result = await sender.Send(new UncoupleVehiclesCommand { Id = id }, cancellationToken);

            return result.Match<ActionResult<VehicleCouplingDto>>(
                entity => Ok(VehicleCouplingDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        /// <summary>Зчіпку змінює той, за ким зараз тягач, або адміністратор.</summary>
        private async Task<bool> CanCoupleAsync(VehicleId tractorId, CancellationToken cancellationToken)
        {
            if (User.IsPrivileged())
                return true;

            var assignment = await queries.GetActiveAssignmentAsync(tractorId, cancellationToken);
            return assignment.Match(a => a.UserId.Value == User.GetUserId(), () => false);
        }

        private static ObjectResult NotTheHolder() => new(new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Доступ заборонено",
            Detail = "Зчіпку змінює лише той, за ким тягач, або адміністратор."
        })
        {
            StatusCode = StatusCodes.Status403Forbidden
        };
    }
}
