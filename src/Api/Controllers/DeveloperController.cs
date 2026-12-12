using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Api.DTOs;
using Api.Security;
using Application.Common.Interfaces;
using Domain.Models.Developer;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

/// <summary>Кабінет розробника: коди доступу, компанії та їхні запити.</summary>
[ApiController]
[Route("developer")]
[Authorize(Policy = Policies.AppDeveloper)]
public class DeveloperController(ApplicationDbContext context, IFileStorage storage) : ControllerBase
{
    private const string WrongCode = "Код неправильний або вже недійсний.";

    [HttpPost("redeem")]
    [EnableRateLimiting(RateLimits.Login)]
    public async Task<ActionResult<DeveloperCompanyDto>> Redeem(
        [FromBody] RedeemDeveloperCodeDto request, CancellationToken cancellationToken)
    {
        var parts = (request.Code ?? "").Trim().ToUpperInvariant().Split('-', 2);
        var grant = parts.Length == 2
            ? await context.DeveloperGrants.FirstOrDefaultAsync(g => g.CodeId == parts[0], cancellationToken)
            : null;
        var now = DateTime.UtcNow;
        if (grant is null || !grant.CodeUsable(now))
            return BadRequest(WrongCode);

        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(DeveloperAccessController.Hash(parts[1])),
                Encoding.ASCII.GetBytes(grant.CodeHash)))
        {
            grant.Attempts++;
            await context.SaveChangesAsync(cancellationToken);
            return BadRequest(WrongCode);
        }

        grant.Activate(User.GetUserId()!.Value, now);
        context.DeveloperAudit.Add(Entry(grant, "enter", "developer/redeem"));
        await context.SaveChangesAsync(cancellationToken);
        return Ok((await CompaniesOfAsync(cancellationToken)).First(c => c.CompanyId == grant.CompanyId));
    }

    [HttpGet("companies")]
    public async Task<ActionResult<IReadOnlyList<DeveloperCompanyDto>>> Companies(CancellationToken cancellationToken)
        => Ok(await CompaniesOfAsync(cancellationToken));

    [HttpPost("companies/{companyId:guid}/enter")]
    public async Task<IActionResult> Enter(Guid companyId, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId()!.Value;
        var now = DateTime.UtcNow;
        var grant = await context.DeveloperGrants.AsNoTracking().FirstOrDefaultAsync(
            g => g.CompanyId == companyId && g.DeveloperUserId == userId && g.RevokedAt == null && g.ExpiresAt > now,
            cancellationToken);
        if (grant is null) return NotFound();

        context.DeveloperAudit.Add(Entry(grant, "enter", "developer/companies"));
        await context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    /// <summary>Запити всіх компаній: лише сам запит і назва компанії, без інших даних.</summary>
    [HttpGet("requests")]
    public async Task<ActionResult<IReadOnlyList<DeveloperRequestDto>>> Requests(CancellationToken cancellationToken)
    {
        var rows = await context.DeveloperRequests.IgnoreQueryFilters().AsNoTracking()
            .OrderByDescending(r => r.CreatedAt).Take(500)
            .ToListAsync(cancellationToken);
        var companyIds = rows.Select(r => r.CompanyId).Distinct().ToList();
        var companies = await context.Companies.AsNoTracking()
            .Where(c => companyIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
        return Ok(rows.Select(r => DeveloperRequestDto.FromDomain(r, companies.GetValueOrDefault(r.CompanyId), null))
            .ToList());
    }

    [HttpGet("requests/{id:guid}/file")]
    public async Task<IActionResult> File(Guid id, CancellationToken cancellationToken)
    {
        var file = await context.DeveloperRequests.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.Id == id).Select(r => r.File).FirstOrDefaultAsync(cancellationToken);
        return file is null
            ? NotFound()
            : File(await storage.ReadAsync(file.StorageKey, cancellationToken), file.ContentType, file.OriginalName);
    }

    [HttpPatch("requests/{id:guid}")]
    public async Task<IActionResult> SetStatus(
        Guid id, [FromBody] SetDeveloperRequestStatusDto request, CancellationToken cancellationToken)
    {
        if (!DeveloperRequestStatuses.All.Contains(request.Status)) return BadRequest("Такого статусу немає.");
        var row = await context.DeveloperRequests.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (row is null) return NotFound();

        (row.Status, row.UpdatedAt) = (request.Status, DateTime.UtcNow);
        await context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private DeveloperAudit Entry(DeveloperGrant grant, string method, string path) => new()
    {
        CompanyId = grant.CompanyId,
        GrantId = grant.Id,
        DeveloperUserId = User.GetUserId()!.Value,
        Method = method,
        Path = path,
        Status = 200
    };

    private async Task<List<DeveloperCompanyDto>> CompaniesOfAsync(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId()!.Value;
        var now = DateTime.UtcNow;
        var grants = await context.DeveloperGrants.AsNoTracking()
            .Where(g => g.DeveloperUserId == userId && g.RevokedAt == null && g.ExpiresAt > now)
            .OrderByDescending(g => g.ExpiresAt)
            .ToListAsync(cancellationToken);
        var ids = grants.Select(g => g.CompanyId).Distinct().ToList();
        var names = await context.Companies.AsNoTracking().Where(c => ids.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
        return grants.DistinctBy(g => g.CompanyId)
            .Select(g => new DeveloperCompanyDto(g.CompanyId, names.GetValueOrDefault(g.CompanyId) ?? "",
                JsonSerializer.Deserialize<Dictionary<string, string>>(g.Permissions)!, g.ExpiresAt!.Value))
            .ToList();
    }
}
