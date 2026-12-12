using System.Text.RegularExpressions;
using Api.DTOs;
using Api.Security;
using Domain.Models.Localization;
using Domain.Models.Users;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

/// <summary>Мова й вигляд, спільні для всіх пристроїв користувача, та мова компанії.</summary>
[ApiController]
[Route("auth")]
[Authorize]
[AllowWhenRestricted]
public partial class PreferencesController(ApplicationDbContext context) : ControllerBase
{
    private static readonly string[] Themes = ["light", "dark", "system"];

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex Color();

    [HttpGet("preferences")]
    [ProducesResponseType(typeof(PreferencesDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PreferencesDto>> Get(CancellationToken cancellationToken)
    {
        var user = await CurrentAsync(cancellationToken);
        if (user is null) return NotFound();

        var company = await context.Companies.AsNoTracking()
            .Where(c => c.Id == user.CompanyId).Select(c => c.LanguageCode).FirstOrDefaultAsync(cancellationToken);
        return Ok(new PreferencesDto(user.LanguageCode, user.Theme, user.AccentColor,
            company ?? LanguageCodes.Ukrainian));
    }

    /// <summary>Пропущене поле не змінюється.</summary>
    [HttpPut("preferences")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Put([FromBody] SetPreferencesDto request, CancellationToken cancellationToken)
    {
        if (request.LanguageCode is { } language && !LanguageCodes.All.Contains(language))
            return BadRequest("Такої мови немає.");
        if (request.Theme is { } theme && !Themes.Contains(theme))
            return BadRequest("Такої теми немає.");
        if (request.AccentColor is { } color && !Color().IsMatch(color))
            return BadRequest("Колір задається як #RRGGBB.");

        var user = await CurrentAsync(cancellationToken);
        if (user is null) return NotFound();

        user.LanguageCode = request.LanguageCode ?? user.LanguageCode;
        user.Theme = request.Theme ?? user.Theme;
        user.AccentColor = request.AccentColor ?? user.AccentColor;
        await context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPut("company-language")]
    [Authorize(Policy = Policies.CompanyOwner)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> PutCompany(
        [FromBody] SetCompanyLanguageDto request, CancellationToken cancellationToken)
    {
        if (!LanguageCodes.All.Contains(request.LanguageCode))
            return BadRequest("Такої мови немає.");

        var user = await CurrentAsync(cancellationToken);
        var company = user is null
            ? null
            : await context.Companies.FirstOrDefaultAsync(c => c.Id == user.CompanyId, cancellationToken);
        if (company is null) return NotFound();

        company.LanguageCode = request.LanguageCode;
        await context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private async Task<User?> CurrentAsync(CancellationToken cancellationToken)
    {
        var id = new UserId(User.GetUserId() ?? Guid.Empty);
        return await context.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
    }
}
