using Domain.Models.ToolAssignments;
using Application.Common.Interfaces;
using Api.Security;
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
using System.Security.Claims;

namespace Api.Controllers
{
    [ApiController]
    [Route("tool-assignments")]
    public class ToolAssignmentsController(
        IToolAssignmentQueries queries,
        IToolAssignmentControllerService service,
        IFileStorage fileStorage,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(IReadOnlyList<ToolAssignmentDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ToolAssignmentDto>>> GetToolAssignments(
            [FromQuery(Name = "_start")] int? start,
            [FromQuery(Name = "_end")] int? end,
            CancellationToken cancellationToken,
            [FromQuery] Guid? toolId = null,
            [FromQuery] Guid? userId = null,
            [FromQuery] string? state = null)
        {
            if (Modules.Pagination.TryDatabaseChunk(HttpContext, "takenAt", true, out var chunkFrom, out var chunkTake,
                    "toolId", "userId", "state"))
            {
                var (rows, all) = await queries.FilterAsync(
                    toolId, userId, state, chunkFrom, chunkTake, cancellationToken);
                Modules.Pagination.SetContentRange(Response, chunkFrom, rows.Count, all);
                return Ok(rows.Select(ToolAssignmentDto.FromDomain).ToList());
            }

            if (toolId is not null || userId is not null || !string.IsNullOrEmpty(state))
            {
                // Порцію (_take) з пошуком і сортуванням ріже ListChunkFilter — йому потрібен
                // увесь відфільтрований список, інакше лічильник обмежився б 500 записами.
                var (from, count) = Modules.Pagination.IsRequested(start, end)
                    ? Modules.Pagination.ToRange(start!.Value, end!.Value)
                    : (0, Request.Query.ContainsKey("_take") ? int.MaxValue : 500);
                var (found, matching) = await queries.FilterAsync(toolId, userId, state, from, count, cancellationToken);
                Modules.Pagination.SetContentRange(Response, from, found.Count, matching);
                return Ok(found.Select(ToolAssignmentDto.FromDomain).ToList());
            }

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

            // Чуже призначення для працівника не існує.
            return entity.Match<ActionResult<ToolAssignmentDto>>(
                toolAssignmentDto => User.CanActFor(toolAssignmentDto.UserId) ? Ok(toolAssignmentDto) : NotFound(),
                () => NotFound());
        }

        [HttpPost]
        [RequireSelf(Body = "UserId")]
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
                DueAt = request.DueAt,
                Evidence = request.Evidence.ToInput(User)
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
        [RequireSelf(Route = "userId")]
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
        [RequireSelf(Route = "userId")]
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
        [RequireSelf(Route = "userId")]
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

        /// <summary>Скасовує помилкову видачу. Видалення немає: запис лишається в історії.</summary>
        [HttpPatch("{id:guid}/cancel")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(ToolAssignmentDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ToolAssignmentDto>> Cancel(
            Guid id,
            [FromBody] CancelToolAssignmentDto request,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(request.Reason))
                return BadRequest("Вкажіть причину скасування.");

            var result = await sender.Send(new CancelToolAssignmentCommand
            {
                ToolAssignmentId = id,
                CancelledBy = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!),
                Reason = request.Reason
            }, cancellationToken);

            return result.Match<ActionResult<ToolAssignmentDto>>(
                toolAssignment => Ok(ToolAssignmentDto.FromDomain(toolAssignment)),
                error => error.ToObjectResult());
        }

        [HttpPatch("{id:guid}/return")]
        [AllowWhenRestricted]
        [Authorize]
        [ProducesResponseType(typeof(ToolAssignmentDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ToolAssignmentDto>> Return(
            Guid id,
            [FromBody] ReturnToolAssignmentDto request,
            CancellationToken cancellationToken)
        {
            if (!await OwnsAsync(id, cancellationToken))
                return RequireSelfAttribute.Forbidden();

            var command = new ReturnToolAssignmentCommand
            {
                Holder = User.IsPrivileged() ? null : User.GetUserId(),
                ToolAssignmentId = id,
                LocationId = request.ReturnedLocationId,
                ReturnedDetectedToolId = request.ReturnedDetectedToolId,
                Damaged = request.Damaged,
                CompensationAmount = request.CompensationAmount,
                DamageNote = request.DamageNote,
                Evidence = request.Evidence.ToInput(User)
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<ToolAssignmentDto>>(
                toolAssignment => Ok(ToolAssignmentDto.FromDomain(toolAssignment)),
                error => error.ToObjectResult());
        }


        // --- 🔥 батч create ---
        [HttpPost("batch")]
        [RequireSelf(Body = "UserId")]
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
                Evidence = request.Evidence.ToInput(User),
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
            if (!await OwnsAsync(id, cancellationToken))
                return RequireSelfAttribute.Forbidden();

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
        /// <summary>
        /// Чи може поточний користувач змінювати це призначення. Неіснуюче
        /// призначення пропускається далі — 404 поверне сам обробник.
        /// </summary>
        private async Task<bool> OwnsAsync(Guid assignmentId, CancellationToken cancellationToken)
        {
            if (User.IsPrivileged())
                return true;

            var assignment = await queries.GetByIdAsync(new ToolAssignmentId(assignmentId), cancellationToken);
            return assignment.Match(a => User.CanActFor(a.UserId.Value), () => true);
        }

        /// <summary>Додає фото пошкодження до повернення, оформленого як пошкоджене.</summary>
        [HttpPost("{id:guid}/damage-photo")]
        [ImageUpload]
        [AllowWhenRestricted]
        [Authorize]
        [Consumes("multipart/form-data")]
        [ProducesResponseType(typeof(ToolAssignmentDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ToolAssignmentDto>> UploadDamagePhoto(
            Guid id,
            [FromForm] UploadDamagePhotoDto request,
            CancellationToken cancellationToken)
        {
            if (request.File is null || request.File.Length == 0)
                return BadRequest("File is required.");

            if (request.File.ContentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) != true)
                return BadRequest("Only image files are accepted.");

            // Фото додає той, хто повертав інструмент, або адміністратор.
            var assignment = await queries.GetByIdAsync(new ToolAssignmentId(id), cancellationToken);
            if (assignment.Match(a => !User.CanActFor(a.UserId.Value), () => true))
                return NotFound();

            await using var stream = request.File.OpenReadStream();

            var result = await sender.Send(new AttachToolAssignmentDamagePhotoCommand
            {
                ToolAssignmentId = id,
                OriginalName = request.File.FileName,
                ContentType = request.File.ContentType,
                FileStream = stream
            }, cancellationToken);

            return result.Match<ActionResult<ToolAssignmentDto>>(
                toolAssignment => Ok(ToolAssignmentDto.FromDomain(toolAssignment)),
                error => error.ToObjectResult());
        }

        /// <summary>Фото пошкодження: бачить працівник, який повертав, і адміністратор.</summary>
        [HttpGet("{id:guid}/damage-photo")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetDamagePhoto(Guid id, CancellationToken cancellationToken)
        {
            var assignment = await queries.GetByIdAsync(new ToolAssignmentId(id), cancellationToken);
            // Match у LanguageExt не повертає null, тому значення дістається так.
            var photo = assignment
                .Filter(a => User.CanActFor(a.UserId.Value))
                .MatchUnsafe(a => a.DamagePhoto, () => null);

            if (photo is null)
                return NotFound();

            var content = await fileStorage.ReadAsync(photo.StorageKey, cancellationToken);
            return File(content, photo.ContentType, photo.OriginalName);
        }

        [HttpPost("batch/return")]
        [AllowWhenRestricted]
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

            foreach (var item in request.Items)
            {
                if (!await OwnsAsync(item.ToolAssignmentId, cancellationToken))
                    return RequireSelfAttribute.Forbidden();
            }

            var command = new ReturnToolAssignmentsCommand
            {
                Holder = User.IsPrivileged() ? null : User.GetUserId(),
                Evidence = request.Evidence.ToInput(User),
                Items = request.Items
                    .Select(item => new ReturnToolAssignmentsCommandItem
                    {
                        ToolAssignmentId = item.ToolAssignmentId,
                        LocationId = item.LocationId,
                        ReturnedDetectedToolId = item.ReturnedDetectedToolId,
                        Damaged = item.Damaged,
                        DamageNote = item.DamageNote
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