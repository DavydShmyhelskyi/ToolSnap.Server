using Application.Common.Interfaces;
using Api.Security;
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
        IDictionaryAccess access,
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
        [Authorize(Policy = Policies.DictionaryEditor)]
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
        [Authorize(Policy = Policies.DictionaryEditor)]
        [ProducesResponseType(typeof(VehicleModelDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleModelDto>> Update(
            Guid id,
            [FromBody] UpdateVehicleModelDto request,
            CancellationToken cancellationToken)
        {
            var entryId = new VehicleModelId(id);
            var title = request.Title.Trim().ToLower();
            var brandId = new VehicleBrandId(request.VehicleBrandId);
            var categoryId = new VehicleCategoryId(request.VehicleCategoryId);
            if (await access.CheckEditAsync<VehicleModel>(
                    e => e.Id == entryId, e => e.Id != entryId && e.VehicleBrandId == brandId && e.VehicleCategoryId == categoryId && e.Title == title, cancellationToken) is { } refusal)
                return refusal.ToObjectResult();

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
        [Authorize(Policy = Policies.DictionaryEditor)]
        [ProducesResponseType(typeof(VehicleModelDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleModelDto>> Delete(Guid id, CancellationToken cancellationToken)
        {
            var entryId = new VehicleModelId(id);
            if (await access.CheckEditAsync<VehicleModel>(
                    e => e.Id == entryId, null, cancellationToken) is { } refusal)
                return refusal.ToObjectResult();

            var result = await sender.Send(new DeleteVehicleModelCommand { Id = id }, cancellationToken);

            return result.Match<ActionResult<VehicleModelDto>>(
                entity => Ok(VehicleModelDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }
    }
}
