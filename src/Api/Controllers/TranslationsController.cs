using System.Security.Cryptography;
using System.Text;
using Api.DTOs;
using Api.Security;
using Application.Common.Localization;
using Domain.Models.Localization;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

/// <summary>
/// Словники перекладів: вбудовані рядки є в клієнтах, тут — лише те, що їх перекриває,
/// і назви системних довідників за ідентифікатором.
/// </summary>
[ApiController]
public class TranslationsController(ApplicationDbContext context) : ControllerBase
{
    [HttpGet("languages")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<LanguageDto>>> Languages(CancellationToken cancellationToken)
        => Ok(await context.Languages.AsNoTracking().OrderByDescending(l => l.Code)
            .Select(l => new LanguageDto(l.Code, l.Name)).ToListAsync(cancellationToken));

    /// <summary>Увесь словник мови одним запитом; незмінений — 304 за <c>If-None-Match</c>.</summary>
    [HttpGet("translations/{language}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TranslationsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TranslationsDto>> Get(string language, CancellationToken cancellationToken)
    {
        if (!await context.Languages.AnyAsync(l => l.Code == language, cancellationToken))
            return NotFound();

        var entries = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (language == LanguageCodes.English)
            foreach (var (id, title) in await SystemTitlesAsync(cancellationToken))
                if (SystemDictionaryNames.TryEnglish(title, out var english))
                    entries[$"dict.{id}"] = english;

        foreach (var row in await context.Translations.AsNoTracking()
                     .Where(t => t.LanguageCode == language)
                     .ToListAsync(cancellationToken))
            entries[row.Key] = row.Value;

        var text = new StringBuilder();
        foreach (var (key, value) in entries)
            text.Append(key).Append('\u0001').Append(value).Append('\u0002');
        var version = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];

        var tag = $"\"{version}\"";
        Response.Headers.ETag = tag;
        return Request.Headers.IfNoneMatch.ToString() == tag
            ? StatusCode(StatusCodes.Status304NotModified)
            : Ok(new TranslationsDto(language, version, entries));
    }

    [HttpPut("translations/{language}")]
    [Authorize(Policy = Policies.AppDeveloper)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Put(
        string language, [FromBody] SetTranslationDto request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Key) || request.Key.Length > 200
            || string.IsNullOrWhiteSpace(request.Value) || request.Value.Length > 2000)
            return BadRequest("Вкажіть ключ і значення.");
        if (!await context.Languages.AnyAsync(l => l.Code == language, cancellationToken))
            return NotFound();

        var row = await context.Translations.FirstOrDefaultAsync(
            t => t.LanguageCode == language && t.Key == request.Key, cancellationToken);
        if (row is null)
            context.Translations.Add(new Translation
                { LanguageCode = language, Key = request.Key, Value = request.Value });
        else
            (row.Value, row.UpdatedAt) = (request.Value, DateTime.UtcNow);
        await context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpDelete("translations/{language}")]
    [Authorize(Policy = Policies.AppDeveloper)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(
        string language, [FromQuery] string key, CancellationToken cancellationToken)
    {
        await context.Translations.Where(t => t.LanguageCode == language && t.Key == key)
            .ExecuteDeleteAsync(cancellationToken);
        return NoContent();
    }

    private async Task<List<(Guid Id, string Title)>> SystemTitlesAsync(CancellationToken cancellationToken)
    {
        var rows = new List<(Guid, string)>();
        rows.AddRange((await context.Roles.AsNoTracking().ToListAsync(cancellationToken))
            .Select(x => (x.Id.Value, x.Title)));
        rows.AddRange((await context.ToolTypes.AsNoTracking().ToListAsync(cancellationToken))
            .Select(x => (x.Id.Value, x.Title)));
        rows.AddRange((await context.ToolSubtypes.AsNoTracking().ToListAsync(cancellationToken))
            .Select(x => (x.Id.Value, x.Title)));
        rows.AddRange((await context.ToolStatuses.AsNoTracking().ToListAsync(cancellationToken))
            .Select(x => (x.Id.Value, x.Title)));
        rows.AddRange((await context.LocationTypes.AsNoTracking().ToListAsync(cancellationToken))
            .Select(x => (x.Id.Value, x.Title)));
        // Довідники техніки з власними записами компаній: лише системні (без компанії).
        rows.AddRange((await context.VehicleCategories.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.CompanyId == null).ToListAsync(cancellationToken))
            .Select(x => (x.Id.Value, x.Title)));
        rows.AddRange((await context.VehicleStatuses.AsNoTracking().ToListAsync(cancellationToken))
            .Select(x => (x.Id.Value, x.Title)));
        rows.AddRange((await context.VehicleDocumentTypes.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.CompanyId == null).ToListAsync(cancellationToken))
            .Select(x => (x.Id.Value, x.Title)));
        // Службові моделі «тип (generic)» називаються за системним типом чи категорією.
        rows.AddRange((await context.Models.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.IsGeneric).ToListAsync(cancellationToken))
            .Select(x => (x.Id.Value, x.Title)));
        // «generic <категорія>» без компанії — теж службовий запис, а не введений компанією.
        rows.AddRange((await context.VehicleModels.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.IsGeneric || (x.CompanyId == null && x.Title.StartsWith("generic ")))
                .ToListAsync(cancellationToken))
            .Select(x => (x.Id.Value, x.Title)));
        rows.AddRange((await context.Contours.AsNoTracking().ToListAsync(cancellationToken))
            .Select(x => (x.Id, x.Title)));
        return rows;
    }
}
