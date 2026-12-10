using Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Статус і результат розпізнавання (docs/services.md, крок 5).</summary>
[ApiController]
[Route("detection-jobs")]
public class DetectionJobsController(DetectionQueueService detection) : ControllerBase
{
    /// <summary>
    /// Статус (<c>queued</c>, <c>processing</c>, <c>succeeded</c>, <c>failed</c>, <c>dead</c>) і
    /// результат у форматі старого POST detect. Перше успішне читання ставить
    /// <c>result_seen_at</c>. Чужий <c>jobId</c> — 404.
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => detection.GetAsync(id, User, cancellationToken);
}
