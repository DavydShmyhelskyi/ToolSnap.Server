using Api.Security;
using Api.Security;
using Api.DTOs;
using Api.Modules.Errors;
using Api.Services.Abstract;
using Application.Common.Interfaces.Queries;
using Application.Entities.PhotoForDetections.Commands;
using Application.Entities.PhotoSessions.Commands;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers
{
    [ApiController]
    [Route("photos-for-detection")]
    public class PhotoForDetectionsController(
        IPhotoForDetectionQueries queries,
        IPhotoForDetectionControllerService service,
        ISender sender,
        Services.DetectionQueueService detection) : ControllerBase
    {
        [HttpGet]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(IReadOnlyList<PhotoForDetectionDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<PhotoForDetectionDto>>> GetPhotosForDetection(
            CancellationToken cancellationToken)
        {
            var photos = await queries.GetAllAsync(cancellationToken);

            var result = photos
                .Select(PhotoForDetectionDto.FromDomain)
                .ToList();

            return Ok(result);
        }

        [HttpGet("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(typeof(PhotoForDetectionDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<PhotoForDetectionDto>> GetById(
            Guid id,
            CancellationToken cancellationToken)
        {
            var entity = await service.Get(id, cancellationToken);

            return entity.Match<ActionResult<PhotoForDetectionDto>>(
                photoDto => Ok(photoDto),
                () => NotFound());
        }

        [HttpGet("session/{sessionId:guid}/files")]
        [RequireOwnPhotoSession(Route = "sessionId", AllowDamageReports = true)]
        [Authorize]
        [ProducesResponseType(typeof(IReadOnlyList<object>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetFilesBySession(
            Guid sessionId,
            CancellationToken cancellationToken,
            [FromQuery] bool thumb = false)
        {
            var command = new GetPhotoFilesBySessionCommand
            {
                PhotoSessionId = sessionId,
                Thumb = thumb
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<IActionResult>(
                Right: files =>
                {
                    if (!files.Any())
                        return NotFound();

                    var response = files.Select(f => new
                    {
                        f.FileName,
                        ContentBase64 = Convert.ToBase64String(f.Content)
                    });

                    return Ok(response);
                },
                Left: ex => ex.ToObjectResult()
            );
        }

        [HttpPost]
        [ImageUpload]
        [RequireOwnPhotoSession]
        [Authorize]
        [Consumes("multipart/form-data")]
        [ProducesResponseType(typeof(PhotoForDetectionDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<PhotoForDetectionDto>> Create(
            [FromForm] CreatePhotoForDetectionDto request,
            CancellationToken cancellationToken)
        {
            if (request.File is null || request.File.Length == 0)
                return BadRequest("File is required.");

            await using var stream = request.File.OpenReadStream();

            var command = new CreatePhotoForDetectionCommand
            {
                PhotoSessionId = request.PhotoSessionId,
                OriginalName = request.File.FileName,
                ContentType = request.File.ContentType,
                FileStream = stream,
                Kind = request.Kind
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<ActionResult<PhotoForDetectionDto>>(
                photo => CreatedAtAction(
                    nameof(GetById),
                    new { id = photo.Id.Value },
                    PhotoForDetectionDto.FromDomain(photo)),
                error => error.ToObjectResult());
        }

        /// <summary>
        /// Ставить розпізнавання в чергу (повторний виклик для тієї самої сесії — те саме завдання)
        /// і чекає результату до <c>Detection:WaitSeconds</c> (типово 50 с): встигло — 200 у
        /// старому форматі (<c>detections</c> + <c>detection</c>) і <c>jobId</c>; ні — 202 з
        /// <c>jobId</c>, статус далі — <c>GET detection-jobs/{id}</c>. <c>?wait=N</c> — чекати не
        /// довше N с (не більше за налаштування).
        /// </summary>
        [HttpPost("detect/{sessionId:guid}")]
        [RequireOwnPhotoSession(Route = "sessionId")]
        [Authorize]
        [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(object), StatusCodes.Status202Accepted)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> DetectTools(
            Guid sessionId,
            [FromQuery] int? wait,
            CancellationToken cancellationToken)
        {
            if (sessionId == Guid.Empty)
                return BadRequest("SessionId is required.");

            // Новий застосунок просить коротке очікування (?wait=5) і далі опитує статус;
            // старий параметра не передає й чекає до Detection:WaitSeconds.
            return await detection.EnqueueAndWaitAsync(sessionId, User, cancellationToken, wait);
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Policy = Policies.CompanyAdmin)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Delete(
            Guid id,
            CancellationToken cancellationToken)
        {
            var command = new DeletePhotoForDetectionCommand
            {
                PhotoForDetectionId = id
            };

            var result = await sender.Send(command, cancellationToken);

            return result.Match<IActionResult>(
                _ => NoContent(),
                error => error.ToObjectResult());
        }
    }
}