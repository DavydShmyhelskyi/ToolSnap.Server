using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Api.DTOs;
using Api.Security;
using Application.Common.Developer;
using Domain.Models.Developer;
using Domain.Models.Users;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

/// <summary>Доступи розробника очима власника компанії: дерево дозволів, код, відкликання, журнал.</summary>
[ApiController]
[Api.Security.NotInShowcase]
[Route("developer-access")]
[Authorize(Policy = Policies.CompanyOwner)]
[AllowWhenRestricted]
public class DeveloperAccessController(ApplicationDbContext context) : ControllerBase
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Hash(string secret) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    private Guid CompanyId => Guid.Parse(User.FindFirst(Api.Services.CurrentTenant.ClaimName)!.Value);

    [HttpGet("tree")]
    public ActionResult<IReadOnlyList<DeveloperSectionDto>> Tree()
        => Ok(DeveloperPermissions.Sections
            .Select(s => new DeveloperSectionDto(s.Key, s.Group, s.View is not null, s.Edit is not null, s.Sensitive))
            .ToList());

    [HttpGet]
    public async Task<ActionResult<DeveloperAccessDto>> Get(CancellationToken cancellationToken)
    {
        var company = CompanyId;
        var now = DateTime.UtcNow;
        var grants = await context.DeveloperGrants.AsNoTracking()
            .Where(g => g.CompanyId == company)
            .OrderByDescending(g => g.CreatedAt).Take(50)
            .ToListAsync(cancellationToken);
        var journal = await context.DeveloperAudit.AsNoTracking()
            .Where(a => a.CompanyId == company)
            .OrderByDescending(a => a.At).Take(200)
            .ToListAsync(cancellationToken);

        var ids = grants.Where(g => g.DeveloperUserId != null).Select(g => g.DeveloperUserId!.Value)
            .Concat(journal.Select(a => a.DeveloperUserId)).Distinct().Select(x => new UserId(x)).ToList();
        // Розробник належить іншій компанії: беремо лише ім'я.
        var names = (await context.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(u => ids.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName }).ToListAsync(cancellationToken))
            .ToDictionary(u => u.Id.Value, u => u.FullName);

        return Ok(new DeveloperAccessDto(
            grants.Select(g => new DeveloperGrantDto(g.Id,
                g.RevokedAt != null ? "revoked"
                : g.Active(now) ? "active"
                : g.CodeUsable(now) ? "waiting"
                : "expired",
                JsonSerializer.Deserialize<Dictionary<string, string>>(g.Permissions)!,
                g.CreatedAt, g.ExpiresAt, g.DurationHours,
                g.DeveloperUserId is { } d ? names.GetValueOrDefault(d) : null)).ToList(),
            journal.Select(a => new DeveloperAuditDto(a.At, a.Method, a.Path, a.Status,
                names.GetValueOrDefault(a.DeveloperUserId))).ToList()));
    }

    /// <summary>Код показується лише тут і один раз.</summary>
    [HttpPost]
    public async Task<ActionResult<CreatedDeveloperGrantDto>> Create(
        [FromBody] CreateDeveloperGrantDto request, CancellationToken cancellationToken)
    {
        if (request.Permissions is null || request.Permissions.Count == 0)
            return BadRequest("Виберіть хоча б один пункт.");
        if (request.Permissions.Any(p => !DeveloperPermissions.IsValid(p.Key, p.Value)))
            return BadRequest("Такого дозволу немає.");
        if (request.DurationHours is < 1 or > 24 * 90)
            return BadRequest("Строк — від години до 90 днів.");

        var codeId = RandomNumberGenerator.GetString(Alphabet, 6);
        var secret = RandomNumberGenerator.GetString(Alphabet, 10);
        var grant = new DeveloperGrant
        {
            CompanyId = CompanyId,
            CreatedByUserId = User.GetUserId()!.Value,
            CodeId = codeId,
            CodeHash = Hash(secret),
            Permissions = JsonSerializer.Serialize(request.Permissions),
            DurationHours = request.DurationHours
        };
        context.DeveloperGrants.Add(grant);
        await context.SaveChangesAsync(cancellationToken);
        return Ok(new CreatedDeveloperGrantDto(grant.Id, $"{codeId}-{secret}",
            grant.CreatedAt + DeveloperGrant.CodeLifetime));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken)
    {
        var company = CompanyId;
        var grant = await context.DeveloperGrants.FirstOrDefaultAsync(
            g => g.Id == id && g.CompanyId == company, cancellationToken);
        if (grant is null) return NotFound();

        grant.RevokedAt ??= DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
