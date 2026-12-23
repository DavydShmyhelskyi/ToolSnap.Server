using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Api.Services.Abstract;
using Application.Common.Interfaces.Queries;
using Application.Entities.DetectedTools.Commands;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("detected-tools")]
    public class DetectedToolsController(
        IDetectedToolQueries queries,
        IDetectedToolControllerService service,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(IReadOnlyList<DetectedToolDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<DetectedToolDto>>> GetDetectedTools(
            [FromQuery(Name = "_start")] int? start,
            [FromQuery(Name = "_end")] int? end,
            CancellationToken cancellationToken)
        {
            var chunk = Modules.Pagination.TryDatabaseChunk(
                HttpContext, "id", false, out var chunkFrom, out var chunkTake);
            if (chunk || Modules.Pagination.IsRequested(start, end))
            {
                var (skip, take) = chunk ? (chunkFrom, chunkTake) : Modules.Pagination.ToRange(start!.Value, end!.Value);
                var page = await queries.GetPageAsync(skip, take, cancellationToken);
                var total = await queries.CountAsync(cancellationToken);

                Modules.Pagination.SetContentRange(Response, skip, page.Count, total);
                return Ok(page.Select(DetectedToolDto.FromDomain).ToList());
            }

            var detectedTools = await queries.GetAllAsync(cancellationToken);

            var result = detectedTools
                .Select(DetectedToolDto.FromDomain)
                .ToList();

            Modules.Pagination.SetContentRange(Response, 0, result.Count, result.Count);
            return Ok(result);
        }

        [HttpGet("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(DetectedToolDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<DetectedToolDto>> GetById(
            Guid id,
            CancellationToken cancellationToken)
        {
            var entity = await service.Get(id, cancellationToken);

            return entity.Match<ActionResult<DetectedToolDto>>(
                detectedToolDto => Ok(detectedToolDto),
                () => NotFound());
        }

        [HttpPost]
        [RequireOwnPhotoSession]
        [Authorize]
        [ProducesResponseType(typeof(DetectedToolDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<DetectedToolDto>> Create(
            [FromBody] CreateDetectedToolDto request,
            CancellationToken cancellationToken)
        {
            var command = new CreateDetectedToolCommand
            {
                PhotoSessionId = request.PhotoSessionId,
                ToolTypeId = request.ToolTypeId,
                BrandId = request.BrandId,
                ModelId = request.ModelId,
                ModelText = request.ModelText,
                SerialNumber = request.SerialNumber,
                Confidence = request.Confidence,
                RedFlagged = request.RedFlagged
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<DetectedToolDto>>(
                detectedTool => CreatedAtAction(
                    nameof(GetById),
                    new { id = detectedTool.Id.Value },
                    DetectedToolDto.FromDomain(detectedTool)),
                error => error.ToObjectResult());
        }

        [HttpPost("batch")]
        [RequireOwnPhotoSession]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<DetectedToolDto>), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<IReadOnlyList<DetectedToolDto>>> CreateBatch(
            [FromBody] CreateDetectedToolsBatchDto request,
            CancellationToken cancellationToken)
        {
            if (request.Items is null || request.Items.Count == 0)
            {
                return BadRequest("Items collection must not be empty.");
            }

            var command = new CreateDetectedToolsCommand
            {
                Items = request.Items
                    .Select(item => new CreateDetectedToolsCommandItem
                    {
                        PhotoSessionId = item.PhotoSessionId,
                        ToolTypeId = item.ToolTypeId,
                        BrandId = item.BrandId,
                        ModelId = item.ModelId,
                        ModelText = item.ModelText,
                        SerialNumber = item.SerialNumber,
                        Confidence = item.Confidence,
                        RedFlagged = item.RedFlagged
                    })
                    .ToList()
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<IReadOnlyList<DetectedToolDto>>>(
                detectedTools =>
                {
                    var dtos = detectedTools
                        .Select(DetectedToolDto.FromDomain)
                        .ToList();

                    // 201 без конкретного Location (бо це колекція)
                    return StatusCode(StatusCodes.Status201Created, (IReadOnlyList<DetectedToolDto>)dtos);
                },
                error => error.ToObjectResult());
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Delete(
            Guid id,
            CancellationToken cancellationToken)
        {
            var command = new DeleteDetectedToolCommand
            {
                DetectedToolId = id
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<IActionResult>(
                _ => NoContent(),
                error => error.ToObjectResult());
        }
    }
}