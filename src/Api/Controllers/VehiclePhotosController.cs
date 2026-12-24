using Api.Security;
using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Entities.VehiclePhotos.Commands;
using Domain.Models.Vehicles;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("vehicle-photos")]
    public class VehiclePhotosController(
        IVehiclePhotoQueries queries,
        IPhotoReader photoFiles,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<VehiclePhotoDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehiclePhotoDto>>> GetAll(CancellationToken cancellationToken)
        {
            var photos = await queries.GetAllAsync(cancellationToken);
            return Ok(photos.Select(VehiclePhotoDto.FromDomain).ToList());
        }

        [HttpGet("vehicle/{vehicleId:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<VehiclePhotoDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<VehiclePhotoDto>>> GetByVehicle(
            Guid vehicleId,
            CancellationToken cancellationToken)
        {
            var photos = await queries.GetByVehicleAsync(new VehicleId(vehicleId), cancellationToken);
            return Ok(photos.Select(VehiclePhotoDto.FromDomain).ToList());
        }

        /// <summary>Одне фото для мініатюри в списках; 204, якщо фото немає.</summary>
        /// <param name="thumb"><c>true</c> — мініатюра JPEG (до 400 пікселів) замість оригіналу.</param>
        [HttpGet("vehicle/{vehicleId:guid}/cover")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> GetCover(
            Guid vehicleId, CancellationToken cancellationToken, [FromQuery] bool thumb = false)
        {
            var photo = await queries.GetCoverAsync(new VehicleId(vehicleId), cancellationToken);
            if (photo?.File is not { } file) return NoContent();

            var (content, contentType) = await photoFiles.ReadAsync(file, thumb, cancellationToken);
            return File(content, contentType);
        }

        /// <summary>Сам файл фото - для карток у пошуку за номером.</summary>
        /// <param name="thumb"><c>true</c> — мініатюра JPEG (до 400 пікселів) замість оригіналу.</param>
        [HttpGet("{id:guid}/file")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetFile(
            Guid id, CancellationToken cancellationToken, [FromQuery] bool thumb = false)
        {
            var photo = await queries.GetByIdAsync(new VehiclePhotoId(id), cancellationToken);

            if (photo.IsNone)
                return NotFound();

            var entity = photo.Match(p => p, () => throw new InvalidOperationException());

            if (entity.File is null)
                return NotFound();

            var (content, contentType) = await photoFiles.ReadAsync(entity.File, thumb, cancellationToken);
            return File(content, contentType, entity.File.OriginalName);
        }

        [HttpPost]
        [ImageUpload]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [Consumes("multipart/form-data")]
        [ProducesResponseType(typeof(VehiclePhotoDto), StatusCodes.Status201Created)]
        public async Task<ActionResult<VehiclePhotoDto>> Create(
            [FromForm] CreateVehiclePhotoDto request,
            CancellationToken cancellationToken)
        {
            if (request.File is null || request.File.Length == 0)
                return BadRequest("File is required.");

            await using var stream = request.File.OpenReadStream();

            var result = await sender.Send(new CreateVehiclePhotoCommand
            {
                VehicleId = request.VehicleId,
                PhotoTypeId = request.PhotoTypeId,
                OriginalName = request.File.FileName,
                ContentType = request.File.ContentType,
                FileStream = stream
            }, cancellationToken);

            return result.Match<ActionResult<VehiclePhotoDto>>(
                photo => Created($"/vehicle-photos/{photo.Id.Value}", VehiclePhotoDto.FromDomain(photo)),
                error => error.ToObjectResult());
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(VehiclePhotoDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<VehiclePhotoDto>> Delete(Guid id, CancellationToken cancellationToken)
        {
            var result = await sender.Send(new DeleteVehiclePhotoCommand { Id = id }, cancellationToken);

            return result.Match<ActionResult<VehiclePhotoDto>>(
                photo => Ok(VehiclePhotoDto.FromDomain(photo)),
                error => error.ToObjectResult());
        }
    }
}
