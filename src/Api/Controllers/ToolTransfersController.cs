using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Api.Services.Abstract;
using Application.Common.Interfaces.Queries;
using Application.Entities.ToolTransfers.Commands;
using Domain.Models.Tools;
using Domain.Models.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("tool-transfers")]
    public class ToolTransfersController(
        IToolTransferQueries queries,
        IToolTransferControllerService service,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(IReadOnlyList<ToolTransferDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolTransferDto>>> GetAll(
            [FromQuery(Name = "_start")] int? start,
            [FromQuery(Name = "_end")] int? end,
            CancellationToken cancellationToken)
        {
            var chunk = Modules.Pagination.TryDatabaseChunk(
                HttpContext, "initiatedAt", true, out var chunkFrom, out var chunkTake);
            if (chunk || Modules.Pagination.IsRequested(start, end))
            {
                var (skip, take) = chunk ? (chunkFrom, chunkTake) : Modules.Pagination.ToRange(start!.Value, end!.Value);
                var page = await queries.GetPageAsync(skip, take, cancellationToken);
                Modules.Pagination.SetContentRange(
                    Response, skip, page.Count, await queries.CountAsync(cancellationToken));
                return Ok(page.Select(ToolTransferDto.FromDomain).ToList());
            }

            var transfers = await queries.GetAllAsync(cancellationToken);
            return Ok(transfers.Select(ToolTransferDto.FromDomain).ToList());
        }

        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(ToolTransferDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ToolTransferDto>> GetById(
            Guid id,
            CancellationToken cancellationToken)
        {
            var result = await service.Get(id, cancellationToken);

            // Передачу бачать лише її учасники та адміністратор.
            return result.Match<ActionResult<ToolTransferDto>>(
                dto => User.CanActFor(dto.FromUserId) || User.CanActFor(dto.ToUserId) ? Ok(dto) : NotFound(),
                () => NotFound());
        }

        [HttpGet("tool/{toolId:guid}")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolTransferDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolTransferDto>>> GetByTool(
            Guid toolId,
            CancellationToken cancellationToken)
        {
            var transfers = await queries.GetAllByToolIdAsync(new ToolId(toolId), cancellationToken);
            return Ok(transfers
                .Where(t => User.CanActFor(t.FromUserId.Value) || User.CanActFor(t.ToUserId.Value))
                .Select(ToolTransferDto.FromDomain)
                .ToList());
        }

        [HttpGet("initiated-by/{userId:guid}")]
        [RequireSelf(Route = "userId")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolTransferDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolTransferDto>>> GetInitiatedByUser(
            Guid userId,
            CancellationToken cancellationToken)
        {
            var transfers = await queries.GetAllByFromUserIdAsync(new UserId(userId), cancellationToken);
            return Ok(transfers.Select(ToolTransferDto.FromDomain).ToList());
        }

        [HttpGet("pending/to/{userId:guid}")]
        [RequireSelf(Route = "userId")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolTransferDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolTransferDto>>> GetPendingForUser(
            Guid userId,
            CancellationToken cancellationToken)
        {
            var transfers = await queries.GetPendingByToUserIdAsync(new UserId(userId), cancellationToken);
            return Ok(transfers.Select(ToolTransferDto.FromDomain).ToList());
        }

        [HttpGet("received-by/{userId:guid}")]
        [RequireSelf(Route = "userId")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolTransferDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolTransferDto>>> GetReceivedByUser(
            Guid userId,
            CancellationToken cancellationToken)
        {
            var transfers = await queries.GetAllByToUserIdAsync(new UserId(userId), cancellationToken);
            return Ok(transfers.Select(ToolTransferDto.FromDomain).ToList());
        }

        [HttpPost]
        [RequireSelf(Body = "FromUserId")]
        [Authorize]
        [ProducesResponseType(typeof(ToolTransferDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolTransferDto>> Initiate(
            [FromBody] InitiateToolTransferDto request,
            CancellationToken cancellationToken)
        {
            var command = new InitiateToolTransferCommand
            {
                FromUserId = request.FromUserId,
                ToUserId = request.ToUserId,
                ToolId = request.ToolId
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ToolTransferDto>>(
                transfer => CreatedAtAction(
                    nameof(GetById),
                    new { id = transfer.Id.Value },
                    ToolTransferDto.FromDomain(transfer)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/accept")]
        [RequireSelf(Body = "ResponderUserId")]
        [Authorize]
        [ProducesResponseType(typeof(ToolTransferDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolTransferDto>> Accept(
            Guid id,
            [FromBody] RespondToToolTransferDto request,
            CancellationToken cancellationToken)
        {
            var command = new AcceptToolTransferCommand
            {
                TransferId = id,
                ToUserId = request.ResponderUserId,
                Evidence = request.Evidence.ToInput(User)
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ToolTransferDto>>(
                transfer => Ok(ToolTransferDto.FromDomain(transfer)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/reject")]
        [AllowWhenRestricted]
        [RequireSelf(Body = "ResponderUserId")]
        [Authorize]
        [ProducesResponseType(typeof(ToolTransferDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolTransferDto>> Reject(
            Guid id,
            [FromBody] RespondToToolTransferDto request,
            CancellationToken cancellationToken)
        {
            var command = new RejectToolTransferCommand
            {
                TransferId = id,
                ToUserId = request.ResponderUserId
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ToolTransferDto>>(
                transfer => Ok(ToolTransferDto.FromDomain(transfer)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/cancel")]
        [AllowWhenRestricted]
        [RequireSelf(Body = "InitiatorUserId")]
        [Authorize]
        [ProducesResponseType(typeof(ToolTransferDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolTransferDto>> Cancel(
            Guid id,
            [FromBody] CancelToolTransferDto request,
            CancellationToken cancellationToken)
        {
            var command = new CancelToolTransferCommand
            {
                TransferId = id,
                FromUserId = request.InitiatorUserId
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ToolTransferDto>>(
                transfer => Ok(ToolTransferDto.FromDomain(transfer)),
                error => error.ToObjectResult());
        }
    }
}
