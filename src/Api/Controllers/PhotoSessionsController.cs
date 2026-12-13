using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Api.Services.Abstract;
using Application.Common.Interfaces.Queries;
using Application.Entities.PhotoSessions.Commands;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("photo-sessions")]
    public class PhotoSessionsController(
        IPhotoSessionsQueries queries,
        IPhotoSessionControllerService service,
        ISender sender) : ControllerBase
    {
        [HttpGet]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(IReadOnlyList<PhotoSessionDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<PhotoSessionDto>>> GetPhotoSessions(
            CancellationToken cancellationToken,
            [FromQuery] Guid[]? ids = null)
        {
            // Панелі для підписів у таблицях потрібні лише кілька сесій, а для списку — одна порція.
            var photoSessions = ids is { Length: > 0 }
                ? await queries.GetByIdsAsync(ids, cancellationToken)
                : await ChunkAsync(cancellationToken) ?? await queries.GetAllAsync(cancellationToken);

            var subjects = await queries.GetSubjectsAsync(photoSessions, cancellationToken);
            var result = photoSessions
                .Select(session => PhotoSessionDto.FromDomain(session) with
                {
                    UserId = subjects[session.Id.Value].UserId,
                    ToolId = subjects[session.Id.Value].ToolId,
                    VehicleId = subjects[session.Id.Value].VehicleId
                })
                .ToList();

            return Ok(result);
        }

        private static readonly string[] DatabaseSorts = ["id", "createdAt", "latitude", "longitude"];

        /// <summary>
        /// Порція прямо з бази — коли просять лише «з, скільки й у якому порядку». Пошук і фільтри
        /// за іншими полями, як і в решті списків, ріже <see cref="Modules.ListChunkFilter"/>.
        /// </summary>
        private async Task<IReadOnlyList<Domain.Models.PhotoSessions.PhotoSession>?> ChunkAsync(
            CancellationToken cancellationToken)
        {
            var query = Request.Query;
            var sort = query["_sort"].ToString();
            if (!int.TryParse(query["_take"], out var take) || take <= 0
                || !DatabaseSorts.Contains(sort)
                || query.Keys.Any(key => key is not ("_from" or "_take" or "_sort" or "_order")))
                return null;

            _ = int.TryParse(query["_from"], out var from);
            from = Math.Max(from, 0);
            var (rows, total) = await queries.GetChunkAsync(from, Math.Min(take, 5000), sort,
                query["_order"].ToString().Equals("DESC", StringComparison.OrdinalIgnoreCase), cancellationToken);
            Modules.Pagination.SetContentRange(Response, from, rows.Count, total);
            HttpContext.Items[Modules.ListChunkFilter.AlreadyChunked] = true;
            return rows;
        }

        [HttpGet("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(PhotoSessionDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<PhotoSessionDto>> GetById(
            Guid id,
            CancellationToken cancellationToken)
        {
            var entity = await service.Get(id, cancellationToken);

            return entity.Match<ActionResult<PhotoSessionDto>>(
                photoSessionDto => Ok(photoSessionDto),
                () => NotFound());
        }

        [HttpPost]
        [Authorize]
        [ProducesResponseType(typeof(PhotoSessionDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<PhotoSessionDto>> Create(
            [FromBody] CreatePhotoSessionDto request,
            CancellationToken cancellationToken)
        {
            var command = new CreatePhotoSessionCommand
            {
                Latitude = request.Latitude,
                Longitude = request.Longitude,
                ActionTypeId = request.ActionTypeId,
                UserId = User.GetUserId()
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<PhotoSessionDto>>(
                photoSession => CreatedAtAction(
                    nameof(GetById),
                    new { id = photoSession.Id.Value },
                    PhotoSessionDto.FromDomain(photoSession)),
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
            var command = new DeletePhotoSessionCommand
            {
                PhotoSessionId = id
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<IActionResult>(
                _ => NoContent(),
                error => error.ToObjectResult());
        }
    }
}