using Api.DTOs;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Entities.VehicleDocumentTypes.Commands;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("vehicle-document-types")]
    public class VehicleDocumentTypesController(
        IVehicleDocumentTypeQueries queries,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<VehicleDocumentTypeDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehicleDocumentTypeDto>>> GetAll(CancellationToken cancellationToken)
        {
            var items = await queries.GetAllAsync(cancellationToken);
            return Ok(items.Select(VehicleDocumentTypeDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleDocumentTypeDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleDocumentTypeDto>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var item = await queries.GetByIdAsync(new Domain.Models.Vehicles.VehicleDocumentTypeId(id), cancellationToken);

            return item.Match<ActionResult<VehicleDocumentTypeDto>>(
                entity => Ok(VehicleDocumentTypeDto.FromDomain(entity)),
                () => NotFound());
        }

        [HttpPost]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(VehicleDocumentTypeDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<VehicleDocumentTypeDto>> Create(
            [FromBody] CreateVehicleDictionaryDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CreateVehicleDocumentTypeCommand
            {
                Title = request.Title
            }, cancellationToken);

            return result.Match<ActionResult<VehicleDocumentTypeDto>>(
                entity => CreatedAtAction(nameof(GetById), new { id = entity.Id.Value }, VehicleDocumentTypeDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPut("{id:guid}")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(VehicleDocumentTypeDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleDocumentTypeDto>> Update(
            Guid id,
            [FromBody] UpdateVehicleDictionaryDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new UpdateVehicleDocumentTypeCommand
            {
                Id = id,
                Title = request.Title
            }, cancellationToken);

            return result.Match<ActionResult<VehicleDocumentTypeDto>>(
                entity => Ok(VehicleDocumentTypeDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(VehicleDocumentTypeDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleDocumentTypeDto>> Delete(Guid id, CancellationToken cancellationToken)
        {
            var result = await sender.Send(new DeleteVehicleDocumentTypeCommand { Id = id }, cancellationToken);

            return result.Match<ActionResult<VehicleDocumentTypeDto>>(
                entity => Ok(VehicleDocumentTypeDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }
    }
}
