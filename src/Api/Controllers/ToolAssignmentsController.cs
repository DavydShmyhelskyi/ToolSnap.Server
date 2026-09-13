using Api.DTOs;
using Api.Modules.Errors;
using Api.Services.Abstract;
using Application.Common.Interfaces.Queries;
using Application.Entities.ToolAssignments.Commands;
using Domain.Models.Tools;
using Domain.Models.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("tool-assignments")]
    public class ToolAssignmentsController(
        IToolAssignmentQueries queries,
        IToolAssignmentControllerService service,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(IReadOnlyList<ToolAssignmentDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolAssignmentDto>>> GetToolAssignments(
            [FromQuery(Name = "_start")] int? start,
            [FromQuery(Name = "_end")] int? end,
            CancellationToken cancellationToken)
        {
            if (Modules.Pagination.IsRequested(start, end))
            {
                var (skip, take) = Modules.Pagination.ToRange(start!.Value, end!.Value);
                var page = await queries.GetPageAsync(skip, take, cancellationToken);
                var total = await queries.CountAsync(cancellationToken);

                Modules.Pagination.SetContentRange(Response, skip, page.Count, total);
                return Ok(page.Select(ToolAssignmentDto.FromDomain).ToList());
            }

            var toolAssignments = await queries.GetAllAsync(cancellationToken);

            var result = toolAssignments
                .Select(ToolAssignmentDto.FromDomain)
                .ToList();

            Modules.Pagination.SetContentRange(Response, 0, result.Count, result.Count);
            return Ok(result);
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(ToolAssignmentDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ToolAssignmentDto>> GetById(
            Guid id,
            CancellationToken cancellationToken)
        {
            var entity = await service.Get(id, cancellationToken);

            return entity.Match<ActionResult<ToolAssignmentDto>>(
                toolAssignmentDto => Ok(toolAssignmentDto),
                () => NotFound());
        }

        [HttpPost]
        [Authorize]
        [ProducesResponseType(typeof(ToolAssignmentDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<ToolAssignmentDto>> Create(
            [FromBody] CreateToolAssignmentDto request,
            CancellationToken cancellationToken)
        {
            var command = new CreateToolAssignmentCommand
            {
                TakenDetectedToolId = request.TakenDetectedToolId,
                ToolId = request.ToolId,
                UserId = request.UserId,
                LocationId = request.TakenLocationId,
                DueAt = request.DueAt
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ToolAssignmentDto>>(
                toolAssignment => CreatedAtAction(
                    nameof(GetById),
                    new { id = toolAssignment.Id.Value },
                    ToolAssignmentDto.FromDomain(toolAssignment)),
                error => error.ToObjectResult());
        }
        [HttpGet("user/{userId:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolAssignmentDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolAssignmentDto>>> GetByUser(
            Guid userId,
            CancellationToken cancellationToken)
        {
            var assignments = await queries.GetAllByUserAsync(new UserId(userId), cancellationToken);
            return Ok(assignments.Select(ToolAssignmentDto.FromDomain).ToList());
        }

        [HttpGet("user/{userId:guid}/tool/{toolId:guid}/search-active")]
        [Authorize]
        [ProducesResponseType(typeof(ToolAssignmentDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ToolAssignmentDto>> GetActiveByUserAndTool(
    Guid userId,
    Guid toolId,
    CancellationToken cancellationToken)
        {
            var domainUserId = new UserId(userId);
            var domainToolId = new ToolId(toolId);

            var entity = await queries.GetActiveByUserAndToolAsync(
                domainUserId,
                domainToolId,
                cancellationToken);

            return entity.Match<ActionResult<ToolAssignmentDto>>(
                ta => Ok(ToolAssignmentDto.FromDomain(ta)),
                () => NotFound("Active assignment not found for given user & tool"));
        }

        [HttpGet("user/{userId:guid}/tool/{toolId:guid}/search")]
        [Authorize]
        [ProducesResponseType(typeof(ToolAssignmentDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ToolAssignmentDto>> GetLastByUserAndTool(
            Guid userId,
            Guid toolId,
            CancellationToken cancellationToken)
        {
            var domainUserId = new UserId(userId);
            var domainToolId = new ToolId(toolId);

            var entity = await queries.GetLastByUserAndToolAsync(domainUserId, domainToolId, cancellationToken);

            return entity.Match<ActionResult<ToolAssignmentDto>>(
                ta => Ok(ToolAssignmentDto.FromDomain(ta)),
                () => NotFound());
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Delete(
            Guid id,
            CancellationToken cancellationToken)
        {
            var command = new DeleteToolAssignmentCommand
            {
                ToolAssignmentId = id
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<IActionResult>(
                _ => NoContent(),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/return")]
        [Authorize]
        [ProducesResponseType(typeof(ToolAssignmentDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ToolAssignmentDto>> Return(
            Guid id,
            [FromBody] ReturnToolAssignmentDto request,
            CancellationToken cancellationToken)
        {
            var command = new ReturnToolAssignmentCommand
            {
                ToolAssignmentId = id,
                LocationId = request.ReturnedLocationId,
                ReturnedDetectedToolId = request.ReturnedDetectedToolId,
                Damaged = request.Damaged,
                CompensationAmount = request.CompensationAmount,
                DamageNote = request.DamageNote
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ToolAssignmentDto>>(
                toolAssignment => Ok(ToolAssignmentDto.FromDomain(toolAssignment)),
                error => error.ToObjectResult());
        }


        // --- 🔥 батч create ---
        [HttpPost("batch")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolAssignmentDto>), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<IReadOnlyList<ToolAssignmentDto>>> CreateBatch(
            [FromBody] CreateToolAssignmentsBatchDto request,
            CancellationToken cancellationToken)
        {
            if (request.Items is null || request.Items.Count == 0)
                return BadRequest("Items collection must not be empty.");

            var command = new CreateToolAssignmentsCommand
            {
                Items = request.Items
                    .Select(item => new CreateToolAssignmentsCommandItem
                    {
                        TakenDetectedToolId = item.TakenDetectedToolId,
                        ToolId = item.ToolId,
                        UserId = item.UserId,
                        LocationId = item.LocationId,
                        DueAt = item.DueAt
                    })
                    .ToList()
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<IReadOnlyList<ToolAssignmentDto>>>(
                assignments =>
                {
                    var dtos = assignments
                        .Select(ToolAssignmentDto.FromDomain)
                        .ToList();

                    return StatusCode(StatusCodes.Status201Created, (IReadOnlyList<ToolAssignmentDto>)dtos);
                },
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/due")]
        [Authorize]
        [ProducesResponseType(typeof(ToolAssignmentDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolAssignmentDto>> SetDue(
            Guid id,
            [FromBody] SetToolAssignmentDueDto request,
            CancellationToken cancellationToken)
        {
            var command = new SetToolAssignmentDueCommand
            {
                ToolAssignmentId = id,
                DueAt = request.DueAt
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ToolAssignmentDto>>(
                toolAssignment => Ok(ToolAssignmentDto.FromDomain(toolAssignment)),
                error => error.ToObjectResult());
        }

        // --- 🔁 батч return ---
        [HttpPost("batch/return")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolAssignmentDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<IReadOnlyList<ToolAssignmentDto>>> ReturnBatch(
            [FromBody] ReturnToolAssignmentsBatchDto request,
            CancellationToken cancellationToken)
        {
            if (request.Items is null || request.Items.Count == 0)
                return BadRequest("Items collection must not be empty.");

            var command = new ReturnToolAssignmentsCommand
            {
                Items = request.Items
                    .Select(item => new ReturnToolAssignmentsCommandItem
                    {
                        ToolAssignmentId = item.ToolAssignmentId,
                        LocationId = item.LocationId,
                        ReturnedDetectedToolId = item.ReturnedDetectedToolId
                    })
                    .ToList()
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<IReadOnlyList<ToolAssignmentDto>>>(
                assignments =>
                {
                    var dtos = assignments
                        .Select(ToolAssignmentDto.FromDomain)
                        .ToList();

                    return Ok((IReadOnlyList<ToolAssignmentDto>)dtos);
                },
                error => error.ToObjectResult());
        }
    }
}