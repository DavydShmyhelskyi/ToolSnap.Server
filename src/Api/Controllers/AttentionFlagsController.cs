using Api.DTOs;
using Api.Security;
using Application.Common.Interfaces.Services;
using Domain.Models.Evidence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Позначки «потребує уваги» на видачах, поверненнях і передачах.</summary>
[ApiController]
[Route("attention-flags")]
[Authorize(Policy = Policies.CompanyAdmin)]
public class AttentionFlagsController(IActionEvidence evidence) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AttentionFlagDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AttentionFlagDto>>> Get(
        [FromQuery] bool open, CancellationToken cancellationToken)
    {
        var flags = await evidence.FlagsAsync(open, cancellationToken);
        return Ok(flags.Select(AttentionFlagDto.FromDomain).ToList());
    }

    /// <summary>Факти дій по одному запису: час із телефона й на сервері, відстань, пробіг.</summary>
    [HttpGet("evidence/{subjectType}/{subjectId:guid}")]
    [ProducesResponseType(typeof(IReadOnlyList<ActionEvidenceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ActionEvidenceDto>>> GetEvidence(
        string subjectType, Guid subjectId, CancellationToken cancellationToken)
    {
        if (!AttentionSubjects.All.Contains(subjectType))
            return NotFound();

        var rows = await evidence.EvidenceAsync(subjectType, subjectId, cancellationToken);
        return Ok(rows.Select(ActionEvidenceDto.FromDomain).ToList());
    }

    [HttpPatch("{id:guid}/review")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Review(
        Guid id, [FromBody] ReviewAttentionFlagDto request, CancellationToken cancellationToken)
    {
        if (request.Comment?.Length > 1000)
            return BadRequest("Коментар задовгий.");

        return await evidence.ReviewAsync(id, User.GetUserId()!.Value, request.Comment, cancellationToken)
            ? NoContent()
            : NotFound();
    }
}
