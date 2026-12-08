using Domain.Models.ToolInfo;
using Application.Common.Interfaces;
using Api.Security;
using Api.DTOs;
using Api.Services.Abstract;
using Application.Common.Interfaces.Queries;
using Application.Entities.ToolTypes.Commands;
using Api.Modules.Errors;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace Api.Controllers
{
    [ApiController]
    [Route("tool-types")]
    public class ToolTypesController(
        IToolTypeQueries queries,
        IToolTypeControllerService service,
        IDictionaryAccess access,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolTypeDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolTypeDto>>> GetToolTypes(
            CancellationToken cancellationToken)
        {
            var toolTypes = await queries.GetAllAsync(cancellationToken);

            var result = toolTypes
                .Select(t => ToolTypeDto.FromDomain(t))
                .ToList();

            return Ok(result);
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(ToolTypeDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ToolTypeDto>> GetById(
            Guid id,
            CancellationToken cancellationToken)
        {
            var entity = await service.Get(id, cancellationToken);

            return entity.Match<ActionResult<ToolTypeDto>>(
                toolType => Ok(toolType),
                () => NotFound());
        }

        [HttpPost]
        [Authorize(Policy = Policies.DictionaryEditor)]
        [ProducesResponseType(typeof(ToolTypeDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<ToolTypeDto>> Create(
            [FromBody] CreateToolTypeDto request,
            CancellationToken cancellationToken)
        {
            var command = new CreateToolTypeCommand
            {
                Title = request.Title
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ToolTypeDto>>(
                toolType => CreatedAtAction(
                    nameof(GetById),
                    new { id = toolType.Id.Value },
                    ToolTypeDto.FromDomain(toolType)),
                error => error.ToObjectResult());
        }

        [HttpPut("{id:guid}")]
        [Authorize(Policy = Policies.DictionaryEditor)]
        [ProducesResponseType(typeof(ToolTypeDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ToolTypeDto>> Update(
            Guid id,
            [FromBody] UpdateToolTypeDto request,
            CancellationToken cancellationToken)
        {
            var entryId = new ToolTypeId(id);
            var title = request.Title.Trim().ToLower();
            if (await access.CheckEditAsync<ToolType>(
                    e => e.Id == entryId, e => e.Id != entryId && e.Title == title, cancellationToken) is { } refusal)
                return refusal.ToObjectResult();

            var command = new UpdateToolTypeCommand
            {
                ToolTypeId = id,
                Title = request.Title
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ToolTypeDto>>(
                toolType => Ok(ToolTypeDto.FromDomain(toolType)),
                error => error.ToObjectResult());
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Policy = Policies.DictionaryEditor)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Delete(
            Guid id,
            CancellationToken cancellationToken)
        {
            var entryId = new ToolTypeId(id);
            if (await access.CheckEditAsync<ToolType>(
                    e => e.Id == entryId, null, cancellationToken) is { } refusal)
                return refusal.ToObjectResult();

            var command = new DeleteToolTypeCommand
            {
                ToolTypeId = id
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<IActionResult>(
                _ => NoContent(),
                error => error.ToObjectResult());
        }
    }
}