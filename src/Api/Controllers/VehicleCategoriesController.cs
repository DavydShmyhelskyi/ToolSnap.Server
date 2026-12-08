using Domain.Models.Vehicles;
using Application.Common.Interfaces;
using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Entities.VehicleCategories.Commands;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("vehicle-categories")]
    public class VehicleCategoriesController(
        IVehicleCategoryQueries queries,
        IDictionaryAccess access,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<VehicleCategoryDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehicleCategoryDto>>> GetAll(CancellationToken cancellationToken)
        {
            var items = await queries.GetAllAsync(cancellationToken);
            return Ok(items.Select(VehicleCategoryDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleCategoryDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleCategoryDto>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var item = await queries.GetByIdAsync(new Domain.Models.Vehicles.VehicleCategoryId(id), cancellationToken);

            return item.Match<ActionResult<VehicleCategoryDto>>(
                entity => Ok(VehicleCategoryDto.FromDomain(entity)),
                () => NotFound());
        }

        [HttpPost]
        [Authorize(Policy = Policies.DictionaryEditor)]
        [ProducesResponseType(typeof(VehicleCategoryDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<VehicleCategoryDto>> Create(
            [FromBody] CreateVehicleCategoryDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CreateVehicleCategoryCommand
            {
                Title = request.Title,
                UsageUnit = request.UsageUnit
            }, cancellationToken);

            return result.Match<ActionResult<VehicleCategoryDto>>(
                entity => CreatedAtAction(nameof(GetById), new { id = entity.Id.Value }, VehicleCategoryDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPut("{id:guid}")]
        [Authorize(Policy = Policies.DictionaryEditor)]
        [ProducesResponseType(typeof(VehicleCategoryDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleCategoryDto>> Update(
            Guid id,
            [FromBody] UpdateVehicleCategoryDto request,
            CancellationToken cancellationToken)
        {
            var entryId = new VehicleCategoryId(id);
            var title = request.Title.Trim().ToLower();
            if (await access.CheckEditAsync<VehicleCategory>(
                    e => e.Id == entryId, e => e.Id != entryId && e.Title == title, cancellationToken) is { } refusal)
                return refusal.ToObjectResult();

            var result = await sender.Send(new UpdateVehicleCategoryCommand
            {
                Id = id,
                Title = request.Title,
                UsageUnit = request.UsageUnit
            }, cancellationToken);

            return result.Match<ActionResult<VehicleCategoryDto>>(
                entity => Ok(VehicleCategoryDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Policy = Policies.DictionaryEditor)]
        [ProducesResponseType(typeof(VehicleCategoryDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleCategoryDto>> Delete(Guid id, CancellationToken cancellationToken)
        {
            var entryId = new VehicleCategoryId(id);
            if (await access.CheckEditAsync<VehicleCategory>(
                    e => e.Id == entryId, null, cancellationToken) is { } refusal)
                return refusal.ToObjectResult();

            var result = await sender.Send(new DeleteVehicleCategoryCommand { Id = id }, cancellationToken);

            return result.Match<ActionResult<VehicleCategoryDto>>(
                entity => Ok(VehicleCategoryDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }
    }
}
