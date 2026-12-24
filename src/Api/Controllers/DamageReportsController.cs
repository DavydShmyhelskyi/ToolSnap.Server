using Api.DTOs;
using Api.Security;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Services;
using Domain.Models.Files;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[Route("damage-reports")]
[Authorize]
[AllowWhenRestricted]
public class DamageReportsController(
    IDamageReports reports, ApplicationDbContext context, IFileStorage storage) : ControllerBase
{
    private Guid Actor => User.GetUserId()!.Value;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DamageReportDto>>> Get(CancellationToken cancellationToken)
        => Ok((await reports.ListAsync(Actor, User.IsPrivileged(), cancellationToken))
            .Select(DamageReportDto.FromDomain).ToList());

    /// <summary>Невирішені репорти: попередження тому, хто бере.</summary>
    [HttpGet("open")]
    public async Task<ActionResult<IReadOnlyList<DamageReportDto>>> Open(CancellationToken cancellationToken)
        => Ok((await reports.OpenAsync(cancellationToken))
            .Select(r => DamageReportDto.ForViewer(r, Actor, User.IsPrivileged())).ToList());

    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.CompanyAdmin)]
    public async Task<ActionResult<DamageReportDetailsDto>> Details(Guid id, CancellationToken cancellationToken)
    {
        var d = await reports.DetailsAsync(id, cancellationToken);
        return d is null
            ? NotFound()
            : Ok(new DamageReportDetailsDto(DamageReportDto.FromDomain(d.Report), d.ResponsibleName, d.ReporterName,
                d.ItemPrice, d.ItemCreatedAt, d.HeldHours, d.Chain, d.AcknowledgedBy));
    }

    [HttpPost]
    public async Task<ActionResult<DamageReportDto>> Create(
        [FromBody] NewDamageReport request, CancellationToken cancellationToken)
    {
        var (report, refusal) = await reports.CreateAsync(Actor, User.IsPrivileged(), request, cancellationToken);
        return report is null ? BadRequest(refusal) : Ok(DamageReportDto.FromDomain(report));
    }

    [HttpPatch("{id:guid}/decide")]
    [Authorize(Policy = Policies.CompanyAdmin)]
    public async Task<ActionResult<DamageReportDto>> Decide(
        Guid id, [FromBody] DamageDecision request, CancellationToken cancellationToken)
    {
        var (report, refusal) = await reports.DecideAsync(id, Actor, request, cancellationToken);
        if (report is not null) return Ok(DamageReportDto.FromDomain(report));
        return refusal is null ? NotFound() : BadRequest(refusal);
    }

    [HttpPost("{id:guid}/acknowledge")]
    public async Task<IActionResult> Acknowledge(Guid id, CancellationToken cancellationToken)
        => await reports.AcknowledgeAsync(id, Actor, cancellationToken) ? NoContent() : NotFound();

    /// <summary>Рахунок за ремонт — пізніше, тим, хто подав, чи адміністратором.</summary>
    [HttpPost("{id:guid}/invoice")]
    [ImageUpload]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Invoice(
        Guid id, [FromForm] UploadDamagePhotoDto request, CancellationToken cancellationToken)
    {
        var report = await context.DamageReports.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (report is null || (!User.IsPrivileged() && report.ReportedByUserId != Actor)) return NotFound();
        // Рахунок можна додати й після рішення, а замінити той, за яким уже вирішили, — лише адміністрації.
        if (report is { InvoiceFileId: not null, DecidedAt: not null } && !User.IsPrivileged())
            return Conflict("За цими фото вже є дія чи рішення: змінити або додати не можна.");
        if (request.File is not { Length: > 0 } upload
            || upload.ContentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) != true)
            return BadRequest("Додайте фото рахунку.");

        var file = StoredFile.New($"damage-invoices/{id}", upload.FileName, upload.ContentType, upload.Length);
        await using var stream = upload.OpenReadStream();
        await storage.UploadAsync(stream, file.StorageKey, cancellationToken);
        context.Files.Add(file);
        report.InvoiceFileId = file.Id.Value;
        await context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/invoice")]
    public async Task<IActionResult> GetInvoice(Guid id, CancellationToken cancellationToken)
    {
        var report = await context.DamageReports.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (report?.InvoiceFileId is not { } fileId
            || (!User.IsPrivileged() && report.ReportedByUserId != Actor && report.ResponsibleUserId != Actor))
            return NotFound();

        var key = new StoredFileId(fileId);
        var file = await context.Files.AsNoTracking().FirstAsync(f => f.Id == key, cancellationToken);
        return File(await storage.ReadAsync(file.StorageKey, cancellationToken), file.ContentType, file.OriginalName);
    }

    /// <summary>Троє останніх, хто тримав інструмент.</summary>
    [HttpGet("/tools/{toolId:guid}/holders")]
    public async Task<ActionResult<IReadOnlyList<DamageChainLink>>> Holders(
        Guid toolId, CancellationToken cancellationToken)
        => Ok((await reports.HoldersAsync(toolId, 3, cancellationToken))
            .Select(h => h with { TakePhotoSessionId = null, ReturnPhotoSessionId = null }).ToList());
}
