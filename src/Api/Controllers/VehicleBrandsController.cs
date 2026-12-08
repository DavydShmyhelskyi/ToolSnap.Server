using Domain.Models.Vehicles;
using Application.Common.Interfaces;
using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Entities.VehicleBrands.Commands;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("vehicle-brands")]
    public class VehicleBrandsController(
        IVehicleBrandQueries queries,
        IDictionaryAccess access,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<VehicleBrandDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehicleBrandDto>>> GetAll(CancellationToken cancellationToken)
        {
            var items = await queries.GetAllAsync(cancellationToken);
            return Ok(items.Select(VehicleBrandDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleBrandDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleBrandDto>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var item = await queries.GetByIdAsync(new Domain.Models.Vehicles.VehicleBrandId(id), cancellationToken);

            return item.Match<ActionResult<VehicleBrandDto>>(
                entity => Ok(VehicleBrandDto.FromDomain(entity)),
                () => NotFound());
        }

        [HttpPost]
        [Authorize(Policy = Policies.DictionaryEditor)]
        [ProducesResponseType(typeof(VehicleBrandDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<VehicleBrandDto>> Create(
            [FromBody] CreateVehicleDictionaryDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CreateVehicleBrandCommand
            {
                Title = request.Title
            }, cancellationToken);

            return result.Match<ActionResult<VehicleBrandDto>>(
                entity => CreatedAtAction(nameof(GetById), new { id = entity.Id.Value }, VehicleBrandDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPut("{id:guid}")]
        [Authorize(Policy = Policies.DictionaryEditor)]
        [ProducesResponseType(typeof(VehicleBrandDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleBrandDto>> Update(
            Guid id,
            [FromBody] UpdateVehicleDictionaryDto request,
            CancellationToken cancellationToken)
        {
            var entryId = new VehicleBrandId(id);
            var title = request.Title.Trim().ToLower();
            if (await access.CheckEditAsync<VehicleBrand>(
                    e => e.Id == entryId, e => e.Id != entryId && e.Title == title, cancellationToken) is { } refusal)
                return refusal.ToObjectResult();

            var result = await sender.Send(new UpdateVehicleBrandCommand
            {
                Id = id,
                Title = request.Title
            }, cancellationToken);

            return result.Match<ActionResult<VehicleBrandDto>>(
                entity => Ok(VehicleBrandDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Policy = Policies.DictionaryEditor)]
        [ProducesResponseType(typeof(VehicleBrandDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleBrandDto>> Delete(Guid id, CancellationToken cancellationToken)
        {
            var entryId = new VehicleBrandId(id);
            if (await access.CheckEditAsync<VehicleBrand>(
                    e => e.Id == entryId, null, cancellationToken) is { } refusal)
                return refusal.ToObjectResult();

            var result = await sender.Send(new DeleteVehicleBrandCommand { Id = id }, cancellationToken);

            return result.Match<ActionResult<VehicleBrandDto>>(
                entity => Ok(VehicleBrandDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }
    }
}
