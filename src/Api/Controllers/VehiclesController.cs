using Api.Security;
using Api.DTOs;
using Api.Modules;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Entities.Vehicles.Commands;
using Domain.Models;
using Domain.Models.Vehicles;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("vehicles")]
    public class VehiclesController(
        IVehicleQueries queries,
        IVehiclePhotoQueries photoQueries,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<VehicleDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehicleDto>>> GetAll(
            CancellationToken cancellationToken,
            [FromQuery] int? _start = null,
            [FromQuery] int? _end = null)
        {
            if (!Pagination.IsRequested(_start, _end))
            {
                var all = await queries.GetAllAsync(cancellationToken);
                Pagination.SetContentRange(Response, 0, all.Count, all.Count);
                return Ok(all.Select(VehicleDto.FromDomain).ToList());
            }

            var (skip, take) = Pagination.ToRange(_start!.Value, _end!.Value);
            var items = await queries.GetPageAsync(skip, take, cancellationToken);
            var total = await queries.CountAsync(cancellationToken);

            Pagination.SetContentRange(Response, skip, items.Count, total);
            return Ok(items.Select(VehicleDto.FromDomain).ToList());
        }

        /// <summary>
        /// Пошук за частиною номера або VIN. Саме цим користується водій:
        /// вписує кілька цифр і обирає авто, тицьнувши на фото.
        /// </summary>
        [HttpGet("search")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<VehicleSearchResultDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehicleSearchResultDto>>> Search(
            [FromQuery] string plate,
            CancellationToken cancellationToken,
            [FromQuery] int take = 20)
        {
            if (string.IsNullOrWhiteSpace(plate))
                return Ok(Array.Empty<VehicleSearchResultDto>());

            var vehicles = await queries.SearchByPlateAsync(plate, Math.Clamp(take, 1, 50), cancellationToken);

            var result = new List<VehicleSearchResultDto>(vehicles.Count);
            foreach (var vehicle in vehicles)
            {
                var photos = await photoQueries.GetByVehicleAsync(vehicle.Id, cancellationToken);

                result.Add(new VehicleSearchResultDto(
                    vehicle.Id.Value,
                    vehicle.PlateNumber,
                    vehicle.Vin,
                    vehicle.Model?.VehicleCategoryId.Value,
                    vehicle.VehicleModelId.Value,
                    photos.FirstOrDefault()?.Id.Value, SystemEntries.VehicleMarkCode(vehicle.Status?.Title)));
            }

            return Ok(result);
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(VehicleDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<VehicleDto>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var vehicle = await queries.GetByIdAsync(new VehicleId(id), cancellationToken);

            return vehicle.Match<ActionResult<VehicleDto>>(
                entity => Ok(VehicleDto.FromDomain(entity)),
                () => NotFound());
        }

        [HttpPost]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(VehicleDto), StatusCodes.Status201Created)]
        public async Task<ActionResult<VehicleDto>> Create(
            [FromBody] CreateVehicleDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CreateVehicleCommand
            {
                VehicleCategoryId = request.VehicleCategoryId,
                VehicleBrandId = request.VehicleBrandId,
                VehicleModelId = request.VehicleModelId,
                VehicleStatusId = request.VehicleStatusId,
                PlateNumber = request.PlateNumber,
                Vin = request.Vin,
                YearMade = request.YearMade,
                Price = request.Price
            }, cancellationToken);

            return result.Match<ActionResult<VehicleDto>>(
                entity => CreatedAtAction(nameof(GetById), new { id = entity.Id.Value }, VehicleDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPut("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(VehicleDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleDto>> Update(
            Guid id,
            [FromBody] UpdateVehicleDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new UpdateVehicleCommand
            {
                Id = id,
                VehicleCategoryId = request.VehicleCategoryId,
                VehicleBrandId = request.VehicleBrandId,
                VehicleModelId = request.VehicleModelId,
                PlateNumber = request.PlateNumber,
                Vin = request.Vin,
                YearMade = request.YearMade,
                Price = request.Price
            }, cancellationToken);

            return result.Match<ActionResult<VehicleDto>>(
                entity => Ok(VehicleDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/change-status")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(VehicleDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleDto>> ChangeStatus(
            Guid id,
            [FromBody] ChangeVehicleStatusDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new ChangeVehicleStatusCommand
            {
                Id = id,
                VehicleStatusId = request.VehicleStatusId
            }, cancellationToken);

            return result.Match<ActionResult<VehicleDto>>(
                entity => Ok(VehicleDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(VehicleDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehicleDto>> Delete(Guid id, CancellationToken cancellationToken)
        {
            var result = await sender.Send(new DeleteVehicleCommand { Id = id }, cancellationToken);

            return result.Match<ActionResult<VehicleDto>>(
                entity => Ok(VehicleDto.FromDomain(entity)),
                error => error.ToObjectResult());
        }
    }
}
