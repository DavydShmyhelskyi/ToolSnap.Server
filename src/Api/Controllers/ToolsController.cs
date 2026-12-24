using Application.Entities.ToolAssignments.Exceptions;
using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Api.Services.Abstract;
using Application.Common.Interfaces.Queries;
using Application.Entities.Tools.Commands;
using Application.Entities.Tools.Exceptions;
using Domain.Models.ToolInfo;
using Domain.Models.Tools;
using Domain.Models.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("tools")]
    public class ToolsController(
        IToolsQueries queries,
        IToolAssignmentQueries assignmentQueries,
        IToolControllerService service,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolDto>>> GetTools(
            [FromQuery(Name = "_start")] int? start,
            [FromQuery(Name = "_end")] int? end,
            [FromQuery] Guid[]? ids,
            CancellationToken cancellationToken)
        {
            // Batch fetch (?ids=a&ids=b) - lets clients resolve many tools in one
            // round trip instead of N GET /tools/{id} calls.
            if (ids is { Length: > 0 })
            {
                if (ids.Length > 200)
                    return BadRequest("At most 200 ids per request.");

                var byIds = await queries.GetByIdsAsync(
                    ids.Select(id => new ToolId(id)).ToArray(),
                    cancellationToken);

                return Ok(byIds.Select(ToolDto.FromDomain).ToList());
            }

            if (Modules.Pagination.IsRequested(start, end))
            {
                var (skip, take) = Modules.Pagination.ToRange(start!.Value, end!.Value);
                var page = await queries.GetPageAsync(skip, take, cancellationToken);
                var total = await queries.CountAsync(cancellationToken);

                Modules.Pagination.SetContentRange(Response, skip, page.Count, total);
                return Ok(page.Select(ToolDto.FromDomain).ToList());
            }

            var tools = await queries.GetAllAsync(cancellationToken);

            var result = tools
                .Select(ToolDto.FromDomain)
                .ToList();

            Modules.Pagination.SetContentRange(Response, 0, result.Count, result.Count);
            return Ok(result);
        }
        [HttpGet("not-returned/user/{userId:guid}")]
        [RequireSelf(Route = "userId")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolDto>>> GetNotReturnedByUser(
            Guid userId,
            CancellationToken cancellationToken)
        {
            var domainUserId = new UserId(userId);

            var tools = await queries.GetNotReturnedToolsByUserAsync(domainUserId, cancellationToken);

            var result = tools
                .Select(ToolDto.FromDomain)
                .ToList();

            return Ok(result);
        }
        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(ToolDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ToolDto>> GetById(
            Guid id,
            CancellationToken cancellationToken)
        {
            var entity = await service.Get(id, cancellationToken);

            return entity.Match<ActionResult<ToolDto>>(
                toolDto => Ok(toolDto),
                () => NotFound());
        }

        /// <summary>Поточне розташування інструментів — для карти.</summary>
        [HttpGet("placements")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolPlacementDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolPlacementDto>>> GetPlacements(
            CancellationToken cancellationToken)
        {
            var latest = await assignmentQueries.GetLatestPerToolAsync(cancellationToken);
            return Ok(latest.Select(ToolPlacementDto.FromDomain).ToList());
        }

        // GET /tools/search?toolTypeId=...&brandId=...&modelId=...
        [HttpGet("search-available")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolDto>>> GetByTypeBrandModel(
            [FromQuery] Guid toolTypeId,
            [FromQuery] Guid? brandId,
            [FromQuery] Guid? modelId,
            CancellationToken cancellationToken)
        {
            var typeId = new ToolTypeId(toolTypeId);
            BrandId? brand = brandId.HasValue ? new BrandId(brandId.Value) : null;
            ModelId? model = modelId.HasValue ? new ModelId(modelId.Value) : null;

            var tools = await queries.GetAllAvailableByTypeAndModelAsync(
                typeId,
                brand,
                model,
                cancellationToken);

            var result = tools
                .Select(ToolDto.FromDomain)
                .ToList();

            return Ok(result);
        }

        [HttpGet("not-returned/user/{userId:guid}/search")]
        [RequireSelf(Route = "userId")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolDto>>> GetNotReturnedByUserAndTypeBrandModel(
    Guid userId,
    [FromQuery] Guid toolTypeId,
    [FromQuery] Guid? brandId,
    [FromQuery] Guid? modelId,
    CancellationToken cancellationToken)
        {
            var domainUserId = new UserId(userId);
            var typeId = new ToolTypeId(toolTypeId);
            BrandId? brand = brandId.HasValue ? new BrandId(brandId.Value) : null;
            ModelId? model = modelId.HasValue ? new ModelId(modelId.Value) : null;

            var tools = await queries.GetNotReturnedToolsByUserAndTypeAndModelAsync(
                domainUserId,
                typeId,
                brand,
                model,
                cancellationToken);

            var result = tools
                .Select(ToolDto.FromDomain)
                .ToList();

            return Ok(result);
        }

        [HttpPost]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(ToolDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<ToolDto>> Create(
            [FromBody] CreateToolDto request,
            CancellationToken cancellationToken)
        {
            var command = new CreateToolCommand
            {
                ToolTypeId = request.ToolTypeId,
                BrandId = request.BrandId,
                ModelId = request.ModelId,
                ToolStatusId = request.ToolStatusId,
                SerialNumber = request.SerialNumber,
                Price = request.Price
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ToolDto>>(
                tool => CreatedAtAction(
                    nameof(GetById),
                    new { id = tool.Id.Value },
                    ToolDto.FromDomain(tool)),
                error => error.ToObjectResult());
        }

        [HttpPut("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(ToolDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ToolDto>> Update(
            Guid id,
            [FromBody] UpdateToolDto request,
            CancellationToken cancellationToken)
        {
            var command = new UpdateToolCommand
            {
                ToolId = id,
                ToolTypeId = request.ToolTypeId,
                BrandId = request.BrandId,
                ModelId = request.ModelId,
                SerialNumber = request.SerialNumber,
                Price = request.Price,
                ToolStatusId = request.ToolStatusId
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ToolDto>>(
                tool => Ok(ToolDto.FromDomain(tool)),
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
            var command = new DeleteToolCommand
            {
                ToolId = id
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<IActionResult>(
                _ => NoContent(),
                error => error.ToObjectResult());
        }
        [HttpPost("with-assignment")]
        [ImageUpload]
        [RequireSelf(Body = "UserId")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [Consumes("multipart/form-data")]
        [ProducesResponseType(typeof(ToolDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<ToolDto>> CreateWithAssignment(
            [FromForm] CreateToolWithAssignmentDto request,
            CancellationToken cancellationToken)
        {
            if (request.File is null || request.File.Length == 0)
                return BadRequest("File is required.");

            var command = new CreateToolWithAssignmentCommand
            {
                UserId = request.UserId,
                ActionTypeId = request.ActionTypeId,
                PhotoTypeId = request.PhotoTypeId,
                LocationId = request.LocationId,

                ToolTypeId = request.ToolTypeId,
                ToolStatusId = request.ToolStatusId,
                BrandId = request.BrandId,
                ModelId = request.ModelId,
                SerialNumber = request.SerialNumber,
                Price = request.Price,

                OriginalName = request.File.FileName,
                ContentType = request.File.ContentType,
                FileStream = request.File.OpenReadStream()
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ToolDto>>(
                tool => CreatedAtAction(
                    nameof(GetById),
                    new { id = tool.Id.Value },
                    ToolDto.FromDomain(tool)),
                error =>
                {
                    // Якщо команда повертає ToolException – використовуємо твою фабрику помилок
                    if (error is ToolException te)
                        return te.ToObjectResult();
                    if (error is ToolAssignmentException assignmentError)
                        return assignmentError.ToObjectResult();

                    // Якщо все-таки якийсь інший Exception – віддаємо 500
                    return StatusCode(
                        StatusCodes.Status500InternalServerError,
                        new
                        {
                            message = "Unexpected error while creating tool with assignment.",
                            detail = error.Message
                        });
                });
        }

        [HttpPatch("{id:guid}/change-status")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(ToolDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ToolDto>> ChangeStatus(
            Guid id,
            [FromBody] ChangeToolStatusDto request,
            CancellationToken cancellationToken)
        {
            var command = new ChangeToolStatusCommand
            {
                ToolId = id,
                ToolStatusId = request.ToolStatusId
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ToolDto>>(
                tool => Ok(ToolDto.FromDomain(tool)),
                error => error.ToObjectResult());
        }

        // GET /tools/search-any?toolTypeId=...&brandId=...
        [HttpGet("search-any")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolDto>>> SearchAnyTools(
            [FromQuery] Guid? toolTypeId,
            [FromQuery] Guid? brandId,
            CancellationToken cancellationToken)
        {
            // Якщо жодного фільтра немає — повертаємо всі
            if (toolTypeId is null && brandId is null)
            {
                var allTools = await queries.GetAllAsync(cancellationToken);

                var allResult = allTools
                    .Select(ToolDto.FromDomain)
                    .ToList();

                return Ok(allResult);
            }

            // Перетворюємо в domain-типи при наявності
            ToolTypeId? type = toolTypeId is not null ? new ToolTypeId(toolTypeId.Value) : null;
            BrandId? brand = brandId is not null ? new BrandId(brandId.Value) : null;

            // Викликаємо твій новий запит
            var tools = await queries.GetAnyToolsByTypeAndBrandAsync(
                type,
                brand,
                cancellationToken);

            var result = tools
                .Select(ToolDto.FromDomain)
                .ToList();

            return Ok(result);
        }
    }
}