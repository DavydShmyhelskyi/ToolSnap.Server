using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Entities.ToolLiabilities.Commands;
using Domain.Models.Tools;
using Domain.Models.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("tool-valuations")]
    public class ToolValuationsController(IToolLiabilityQueries queries, ISender sender) : ControllerBase
    {
        [HttpGet("inventory")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(InventoryStatsDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<InventoryStatsDto>> GetInventoryStats(CancellationToken cancellationToken)
        {
            var (totalValue, toolCount) = await queries.GetInventoryStatsAsync(cancellationToken);
            return Ok(new InventoryStatsDto(totalValue, toolCount));
        }

        [HttpGet("worker/{userId:guid}")]
        [RequireSelf(Route = "userId")]
        [Authorize]
        [ProducesResponseType(typeof(WorkerOnHandsStatsDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<WorkerOnHandsStatsDto>> GetWorkerOnHandsStats(
            Guid userId,
            CancellationToken cancellationToken)
        {
            var (totalValue, toolCount) = await queries.GetWorkerOnHandsStatsAsync(new UserId(userId), cancellationToken);
            return Ok(new WorkerOnHandsStatsDto(userId, totalValue, toolCount));
        }

        [HttpGet("liabilities")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(IReadOnlyList<ToolLiabilityDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolLiabilityDto>>> GetAll(CancellationToken cancellationToken)
        {
            var liabilities = await queries.GetAllAsync(cancellationToken);
            return Ok(liabilities.Select(ToolLiabilityDto.FromDomain).ToList());
        }

        [HttpGet("liabilities/tool/{toolId:guid}")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(IReadOnlyList<ToolLiabilityDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolLiabilityDto>>> GetByTool(
            Guid toolId,
            CancellationToken cancellationToken)
        {
            var liabilities = await queries.GetAllByToolAsync(new ToolId(toolId), cancellationToken);
            return Ok(liabilities.Select(ToolLiabilityDto.FromDomain).ToList());
        }

        [HttpGet("liabilities/worker/{userId:guid}")]
        [RequireSelf(Route = "userId")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(IReadOnlyList<ToolLiabilityDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolLiabilityDto>>> GetByWorker(
            Guid userId,
            CancellationToken cancellationToken)
        {
            var liabilities = await queries.GetAllByWorkerAsync(new UserId(userId), cancellationToken);
            return Ok(liabilities.Select(ToolLiabilityDto.FromDomain).ToList());
        }

        [HttpGet("liabilities/worker/{userId:guid}/open")]
        [RequireSelf(Route = "userId")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(IReadOnlyList<ToolLiabilityDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolLiabilityDto>>> GetOpenByWorker(
            Guid userId,
            CancellationToken cancellationToken)
        {
            var liabilities = await queries.GetOpenByWorkerAsync(new UserId(userId), cancellationToken);
            return Ok(liabilities.Select(ToolLiabilityDto.FromDomain).ToList());
        }

        [HttpGet("worker/{userId:guid}/debt")]
        [RequireSelf(Route = "userId")]
        [Authorize]
        [ProducesResponseType(typeof(WorkerDebtStatsDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<WorkerDebtStatsDto>> GetWorkerDebtStats(
            Guid userId,
            CancellationToken cancellationToken)
        {
            var (totalDebt, count) = await queries.GetWorkerDebtStatsAsync(new UserId(userId), cancellationToken);
            return Ok(new WorkerDebtStatsDto(userId, totalDebt, count));
        }

        // Непогашені борги: інструмент пошкоджено або втрачено, компенсації ще не було.
        [HttpGet("liabilities/debts")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(IReadOnlyList<ToolLiabilityDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolLiabilityDto>>> GetDebts(CancellationToken cancellationToken)
        {
            var liabilities = await queries.GetOpenDebtsAsync(cancellationToken);
            return Ok(liabilities.Select(ToolLiabilityDto.FromDomain).ToList());
        }

        [HttpGet("liabilities/worker/{userId:guid}/debts")]
        [RequireSelf(Route = "userId")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(IReadOnlyList<ToolLiabilityDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolLiabilityDto>>> GetDebtsByWorker(
            Guid userId,
            CancellationToken cancellationToken)
        {
            var liabilities = await queries.GetOpenDebtsByWorkerAsync(new UserId(userId), cancellationToken);
            return Ok(liabilities.Select(ToolLiabilityDto.FromDomain).ToList());
        }

        // --- Життєвий цикл матеріальної відповідальності -------------------

        [HttpPatch("liabilities/{id:guid}/damaged")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(ToolLiabilityDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolLiabilityDto>> MarkDamaged(
            Guid id,
            [FromBody] MarkToolLiabilityDamagedDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new MarkToolLiabilityDamagedCommand
            {
                ToolLiabilityId = id,
                CompensationAmount = request.CompensationAmount,
                Note = request.Note
            }, cancellationToken);

            return result.Match<ActionResult<ToolLiabilityDto>>(
                liability => Ok(ToolLiabilityDto.FromDomain(liability)),
                error => error.ToObjectResult());
        }

        [HttpPatch("liabilities/{id:guid}/lost")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(ToolLiabilityDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolLiabilityDto>> MarkLost(
            Guid id,
            [FromBody] MarkToolLiabilityLostDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new MarkToolLiabilityLostCommand
            {
                ToolLiabilityId = id,
                CompensationAmount = request.CompensationAmount,
                Note = request.Note
            }, cancellationToken);

            return result.Match<ActionResult<ToolLiabilityDto>>(
                liability => Ok(ToolLiabilityDto.FromDomain(liability)),
                error => error.ToObjectResult());
        }

        [HttpPatch("liabilities/{id:guid}/compensate")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(ToolLiabilityDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolLiabilityDto>> Compensate(
            Guid id,
            [FromBody] CompensateToolLiabilityDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new CompensateToolLiabilityCommand
            {
                ToolLiabilityId = id,
                Amount = request.Amount,
                Note = request.Note
            }, cancellationToken);

            return result.Match<ActionResult<ToolLiabilityDto>>(
                liability => Ok(ToolLiabilityDto.FromDomain(liability)),
                error => error.ToObjectResult());
        }

        [HttpPatch("liabilities/{id:guid}/write-off")]
        [Authorize(Roles = "admin")]
        [ProducesResponseType(typeof(ToolLiabilityDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolLiabilityDto>> WriteOff(
            Guid id,
            [FromBody] WriteOffToolLiabilityDto request,
            CancellationToken cancellationToken)
        {
            var result = await sender.Send(new WriteOffToolLiabilityCommand
            {
                ToolLiabilityId = id,
                Note = request.Note
            }, cancellationToken);

            return result.Match<ActionResult<ToolLiabilityDto>>(
                liability => Ok(ToolLiabilityDto.FromDomain(liability)),
                error => error.ToObjectResult());
        }
    }
}
