using Api.DTOs;
using Api.Security;
using Domain.Models.Tools;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

/// <summary>Кличку інструмента задає й змінює лише адміністратор.</summary>
[ApiController]
[Route("tools/{id:guid}/nickname")]
[Authorize(Policy = Policies.CompanyAdmin)]
public class ToolNicknamesController(ApplicationDbContext context) : ControllerBase
{
    [HttpPut]
    public async Task<ActionResult<ToolDto>> Put(
        Guid id, [FromBody] ToolNicknameDto request, CancellationToken cancellationToken)
    {
        var nickname = Clean(request.Nickname);
        var note = Clean(request.Note);
        if (nickname?.Length > Tool.NicknameLength || note?.Length > Tool.NicknameNoteLength)
            return BadRequest($"Кличка — до {Tool.NicknameLength} символів, пояснення — до {Tool.NicknameNoteLength}.");

        var toolId = new ToolId(id);
        var tool = await context.Tools.Include(t => t.Model)
            .FirstOrDefaultAsync(t => t.Id == toolId, cancellationToken);
        if (tool is null) return NotFound();

        // Унікальна в межах компанії без огляду на регістр.
        var lower = nickname?.ToLower();
        if (lower is not null && await context.Tools.AnyAsync(
                t => t.Id != toolId && t.Nickname != null && t.Nickname.ToLower() == lower, cancellationToken))
            return Conflict("Інструмент із такою кличкою вже є.");

        tool.SetNickname(nickname, note, request.InGemini);
        await context.SaveChangesAsync(cancellationToken);
        return Ok(ToolDto.FromDomain(tool));
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
