using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Entities.VehicleDocuments.Commands;
using Domain.Models.Vehicles;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("vehicle-documents")]
    public class VehicleDocumentsController(
        IVehicleOperationQueries queries,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<VehicleDocumentDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehicleDocumentDto>>> GetAll(CancellationToken cancellationToken)
        {
            var items = await queries.GetDocumentsAsync(cancellationToken);
            return Ok(items.Select(VehicleDocumentDto.FromDomain).ToList());
        }

        /// <summary>Документи, строк дії яких спливає у найближчі дні.</summary>
        [HttpGet("expiring")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(IReadOnlyList<VehicleDocumentDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehicleDocumentDto>>> GetExpiring(
            CancellationToken cancellationToken,
            [FromQuery] int days = 30)
        {
            var threshold = DateTime.UtcNow.AddDays(Math.Clamp(days, 1, 365));
            var items = await queries.GetExpiringDocumentsAsync(threshold, cancellationToken);
            return Ok(items.Select(VehicleDocumentDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleDocumentDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleDocumentDto>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var item = await queries.GetDocumentByIdAsync(new VehicleDocumentId(id), cancellationToken);

            return item.Match<ActionResult<VehicleDocumentDto>>(
                entity => Ok(VehicleDocumentDto.FromDomain(entity)),
                () => NotFound());
        }

        [HttpPost]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(VehicleDocumentDto), StatusCodes.Status201Created)]
        public async Task<ActionResult<VehicleDocumentDto>> Create(
            [FromBody] CreateVehicleDocumentDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CreateVehicleDocumentCommand
            {
                VehicleId = request.VehicleId,
                VehicleDocumentTypeId = request.VehicleDocumentTypeId,
                Number = request.Number,
                ValidFrom = request.ValidFrom,
                ValidTo = request.ValidTo
            }, cancellationToken);

            return result.Match<ActionResult<VehicleDocumentDto>>(
                entity => CreatedAtAction(nameof(GetById), new { id = entity.Id.Value }, VehicleDocumentDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPut("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(VehicleDocumentDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleDocumentDto>> Update(
            Guid id,
            [FromBody] UpdateVehicleDocumentDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new UpdateVehicleDocumentCommand
            {
                Id = id,
                VehicleDocumentTypeId = request.VehicleDocumentTypeId,
                Number = request.Number,
                ValidFrom = request.ValidFrom,
                ValidTo = request.ValidTo
            }, cancellationToken);

            return result.Match<ActionResult<VehicleDocumentDto>>(
                entity => Ok(VehicleDocumentDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(VehicleDocumentDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleDocumentDto>> Delete(Guid id, CancellationToken cancellationToken)
        {
            var result = await sender.Send(new DeleteVehicleDocumentCommand { Id = id }, cancellationToken);

            return result.Match<ActionResult<VehicleDocumentDto>>(
                entity => Ok(VehicleDocumentDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }
    }
}
