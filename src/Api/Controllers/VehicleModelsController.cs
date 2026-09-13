using Api.DTOs;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Entities.VehicleModels.Commands;
using Domain.Models.Vehicles;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("vehicle-models")]
    public class VehicleModelsController(
        IVehicleModelQueries queries,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<VehicleModelDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehicleModelDto>>> GetAll(CancellationToken cancellationToken)
        {
            var models = await queries.GetAllAsync(cancellationToken);
            return Ok(models.Select(VehicleModelDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleModelDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleModelDto>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var model = await queries.GetByIdAsync(new VehicleModelId(id), cancellationToken);

            return model.Match<ActionResult<VehicleModelDto>>(
                entity => Ok(VehicleModelDto.FromDomain(entity)),
                () => NotFound());
        }

        [HttpPost]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(VehicleModelDto), StatusCodes.Status201Created)]
        public async Task<ActionResult<VehicleModelDto>> Create(
            [FromBody] CreateVehicleModelDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CreateVehicleModelCommand
            {
                Title = request.Title,
                VehicleBrandId = request.VehicleBrandId,
                VehicleCategoryId = request.VehicleCategoryId
            }, cancellationToken);

            return result.Match<ActionResult<VehicleModelDto>>(
                entity => CreatedAtAction(nameof(GetById), new { id = entity.Id.Value }, VehicleModelDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPut("{id:guid}")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(VehicleModelDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleModelDto>> Update(
            Guid id,
            [FromBody] UpdateVehicleModelDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new UpdateVehicleModelCommand
            {
                Id = id,
                Title = request.Title,
                VehicleBrandId = request.VehicleBrandId,
                VehicleCategoryId = request.VehicleCategoryId
            }, cancellationToken);

            return result.Match<ActionResult<VehicleModelDto>>(
                entity => Ok(VehicleModelDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(VehicleModelDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleModelDto>> Delete(Guid id, CancellationToken cancellationToken)
        {
            var result = await sender.Send(new DeleteVehicleModelCommand { Id = id }, cancellationToken);

            return result.Match<ActionResult<VehicleModelDto>>(
                entity => Ok(VehicleModelDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }
    }
}
