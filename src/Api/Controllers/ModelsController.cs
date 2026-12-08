using Domain.Models.ToolInfo;
using Application.Common.Interfaces;
using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Api.Services.Abstract;
using Application.Common.Interfaces.Queries;
using Application.Entities.Models.Commands;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("models")]
    public class ModelsController(
        IModelQueries queries,
        IModelControllerService service,
        IDictionaryAccess access,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ModelDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ModelDto>>> GetModels(
            [FromQuery] Guid? brandId,
            CancellationToken cancellationToken)
        {
            var models = brandId.HasValue
                ? await queries.GetAllByBrandAsync(new Domain.Models.ToolInfo.BrandId(brandId.Value), cancellationToken)
                : await queries.GetAllAsync(cancellationToken);

            var result = models
                .Select(ModelDto.FromDomain)
                .ToList();

            return Ok(result);
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(ModelDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ModelDto>> GetById(
            Guid id,
            CancellationToken cancellationToken)
        {
            var entity = await service.Get(id, cancellationToken);

            return entity.Match<ActionResult<ModelDto>>(
                model => Ok(model),
                () => NotFound());
        }

        [HttpPost]
        [Authorize(Policy = Policies.DictionaryEditor)]
        [ProducesResponseType(typeof(ModelDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<ModelDto>> Create(
            [FromBody] CreateModelDto request,
            CancellationToken cancellationToken)
        {
            var command = new CreateModelCommand
            {
                Title = request.Title,
                BrandId = request.BrandId,
                ToolTypeId = request.ToolTypeId,
                ToolSubtypeId = request.ToolSubtypeId
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ModelDto>>(
                model => CreatedAtAction(
                    nameof(GetById),
                    new { id = model.Id.Value },
                    ModelDto.FromDomain(model)),
                error => error.ToObjectResult());
        }

        [HttpPut("{id:guid}")]
        [Authorize(Policy = Policies.DictionaryEditor)]
        [ProducesResponseType(typeof(ModelDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ModelDto>> Update(
            Guid id,
            [FromBody] UpdateModelDto request,
            CancellationToken cancellationToken)
        {
            var entryId = new ModelId(id);
            var title = request.Title.Trim().ToLower();
            var brandId = new BrandId(request.BrandId);
            var typeId = new ToolTypeId(request.ToolTypeId);
            if (await access.CheckEditAsync<Model>(
                    e => e.Id == entryId, e => e.Id != entryId && e.BrandId == brandId && e.ToolTypeId == typeId && e.Title == title, cancellationToken) is { } refusal)
                return refusal.ToObjectResult();

            var command = new UpdateModelCommand
            {
                ModelId = id,
                Title = request.Title,
                BrandId = request.BrandId,
                ToolTypeId = request.ToolTypeId,
                ToolSubtypeId = request.ToolSubtypeId
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ModelDto>>(
                model => Ok(ModelDto.FromDomain(model)),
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
            var entryId = new ModelId(id);
            if (await access.CheckEditAsync<Model>(
                    e => e.Id == entryId, null, cancellationToken) is { } refusal)
                return refusal.ToObjectResult();

            var command = new DeleteModelCommand
            {
                ModelId = id
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<IActionResult>(
                _ => NoContent(),
                error => error.ToObjectResult());
        }
    }
}