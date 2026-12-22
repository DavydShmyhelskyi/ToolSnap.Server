using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Entities.ToolLiabilities.Commands;
using Application.Entities.ToolLiabilities.Exceptions;
using Domain.Models.ToolLiabilities;
using Domain.Models.Tools;
using Domain.Models.Users;
using LanguageExt;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("tool-valuations")]
    public class ToolValuationsController(
        IToolLiabilityQueries queries,
        IFileStorage fileStorage,
        ISender sender) : ControllerBase
    {
        private const long MaxReceiptBytes = 10 * 1024 * 1024;

        [HttpGet("inventory")]
        [Authorize(Policy = Policies.CompanyAdmin)]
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
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(IReadOnlyList<ToolLiabilityDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolLiabilityDto>>> GetAll(CancellationToken cancellationToken)
        {
            var liabilities = await queries.GetAllAsync(cancellationToken);
            return Ok(liabilities.Select(ToolLiabilityDto.FromDomain).ToList());
        }

        [HttpGet("liabilities/attention")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(IReadOnlyList<ToolLiabilityAttentionDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolLiabilityAttentionDto>>> GetAttention(
            CancellationToken cancellationToken)
        {
            var liabilities = await queries.GetNeedingAttentionAsync(cancellationToken);
            return Ok(liabilities.Select(ToolLiabilityAttentionDto.FromDomain).ToList());
        }

        [HttpGet("liabilities/tool/{toolId:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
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
        [Authorize(Policy = Policies.CompanyAdmin)]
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
        [Authorize(Policy = Policies.CompanyAdmin)]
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
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(IReadOnlyList<ToolLiabilityDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolLiabilityDto>>> GetDebts(CancellationToken cancellationToken)
        {
            var liabilities = await queries.GetOpenDebtsAsync(cancellationToken);
            return Ok(liabilities.Select(ToolLiabilityDto.FromDomain).ToList());
        }

        [HttpGet("liabilities/worker/{userId:guid}/debts")]
        [RequireSelf(Route = "userId")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(IReadOnlyList<ToolLiabilityDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolLiabilityDto>>> GetDebtsByWorker(
            Guid userId,
            CancellationToken cancellationToken)
        {
            var liabilities = await queries.GetOpenDebtsByWorkerAsync(new UserId(userId), cancellationToken);
            return Ok(liabilities.Select(ToolLiabilityDto.FromDomain).ToList());
        }

        // Для самого працівника: лише те, що підтвердив адміністратор.
        [HttpGet("worker/{userId:guid}/liabilities")]
        [RequireSelf(Route = "userId")]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<ToolLiabilityDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolLiabilityDto>>> GetMine(
            Guid userId,
            CancellationToken cancellationToken)
        {
            var liabilities = await queries.GetConfirmedByWorkerAsync(new UserId(userId), cancellationToken);
            return Ok(liabilities.Select(ToolLiabilityDto.FromDomain).ToList());
        }

        // --- Заявки про відшкодування --------------------------------------

        [HttpPost("liabilities/{id:guid}/claim")]
        [AllowWhenRestricted]
        [Authorize]
        [Consumes("multipart/form-data")]
        [ProducesResponseType(typeof(ToolLiabilityDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolLiabilityDto>> SubmitClaim(
            Guid id,
            [FromForm] SubmitToolLiabilityClaimDto request,
            CancellationToken cancellationToken)
        {
            if (request.File is null || request.File.Length == 0)
                return BadRequest("File is required.");
            if (request.File.Length > MaxReceiptBytes)
                return BadRequest("File is larger than 10 MB.");
            // Квитанція — фото або PDF, і тип визначає вміст, а не заголовок запиту: файл потім
            // відкривається в браузері адміністратора, тож SVG чи HTML сюди не пускаємо.
            await using var stream = request.File.OpenReadStream();
            var head = new byte[12];
            var read = await stream.ReadAtLeastAsync(head, head.Length, false, cancellationToken);
            stream.Position = 0;
            if (ImageFiles.DetectReceiptType(head.AsSpan(0, read)) is not { } contentType)
                return BadRequest("Only photos (JPEG, PNG, WebP, HEIC) and PDF files are accepted.");

            // Чужий запис для працівника «не існує».
            var liability = await queries.GetByIdAsync(new ToolLiabilityId(id), cancellationToken);
            if (liability.Match(l => !User.CanActFor(l.UserId.Value), () => true))
                return NotFound();

            return Respond(await sender.Send(new SubmitToolLiabilityClaimCommand
            {
                ToolLiabilityId = id,
                Description = request.Description,
                OriginalName = request.File.FileName,
                ContentType = contentType,
                FileStream = stream
            }, cancellationToken));
        }

        [HttpGet("liabilities/{id:guid}/claim/receipt")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetClaimReceipt(Guid id, CancellationToken cancellationToken)
        {
            var liability = await queries.GetByIdAsync(new ToolLiabilityId(id), cancellationToken);
            if (liability.IsNone)
                return NotFound();

            // Option.Match не вміє повертати null, тому спершу дістаємо сутність.
            var entity = liability.Match(l => l, () => throw new InvalidOperationException());
            if (!User.CanActFor(entity.UserId.Value) || entity.LatestClaim?.Receipt is not { } receipt)
                return NotFound();

            var content = await fileStorage.ReadAsync(receipt.StorageKey, cancellationToken);
            return File(content, receipt.ContentType, receipt.OriginalName);
        }

        [HttpPatch("liabilities/{id:guid}/claim/reject")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(ToolLiabilityDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolLiabilityDto>> RejectClaim(
            Guid id,
            [FromBody] RejectToolLiabilityDto request,
            CancellationToken cancellationToken)
            => Respond(await sender.Send(
                new RejectToolLiabilityClaimCommand { ToolLiabilityId = id, Note = request.Note },
                cancellationToken));

        // --- Записи, якими керує адміністратор -----------------------------

        [HttpPost("liabilities")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(ToolLiabilityDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolLiabilityDto>> Create(
            [FromBody] CreateToolLiabilityDto request,
            CancellationToken cancellationToken)
            => Respond(await sender.Send(new CreateToolLiabilityCommand
            {
                ToolAssignmentId = request.ToolAssignmentId,
                Lost = request.Lost,
                CompensationAmount = request.CompensationAmount,
                Note = request.Note
            }, cancellationToken));

        [HttpPut("liabilities/{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(ToolLiabilityDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolLiabilityDto>> Update(
            Guid id,
            [FromBody] UpdateToolLiabilityDto request,
            CancellationToken cancellationToken)
            => Respond(await sender.Send(new UpdateToolLiabilityCommand
            {
                ToolLiabilityId = id,
                CompensationAmount = request.CompensationAmount,
                Note = request.Note
            }, cancellationToken));

        [HttpDelete("liabilities/{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(ToolLiabilityDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolLiabilityDto>> Delete(Guid id, CancellationToken cancellationToken)
            => Respond(await sender.Send(
                new DeleteToolLiabilityCommand { ToolLiabilityId = id },
                cancellationToken));

        [HttpPatch("liabilities/{id:guid}/reject-damage")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(ToolLiabilityDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolLiabilityDto>> RejectDamage(
            Guid id,
            [FromBody] RejectToolLiabilityDto request,
            CancellationToken cancellationToken)
            => Respond(await sender.Send(
                new RejectToolLiabilityDamageCommand { ToolLiabilityId = id, Note = request.Note },
                cancellationToken));

        private ActionResult<ToolLiabilityDto> Respond(Either<ToolLiabilityException, ToolLiability> result)
            => result.Match<ActionResult<ToolLiabilityDto>>(
                liability => Ok(ToolLiabilityDto.FromDomain(liability)),
                error => error.ToObjectResult());

        // --- Життєвий цикл матеріальної відповідальності -------------------

        [HttpPatch("liabilities/{id:guid}/damaged")]
        [Authorize(Policy = Policies.CompanyAdmin)]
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
        [Authorize(Policy = Policies.CompanyAdmin)]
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
        [Authorize(Policy = Policies.CompanyAdmin)]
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
        [Authorize(Policy = Policies.CompanyAdmin)]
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
