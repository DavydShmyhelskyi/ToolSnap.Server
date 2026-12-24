using Api.DTOs;
using Api.Security;
using Application.Common.Behaviours;
using Application.Common.EditPolicy;
using Application.Common.Interfaces;
using Application.Common.Settings;
using Domain.Models.EditPolicy;
using Domain.Models.Files;
using Domain.Models.Locations;
using Domain.Models.Modules;
using Domain.Models.Users;
using Domain.Models.WorkReports;
using Domain.Models.WorkTime;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

/// <summary>
/// Працівник сам редагує зміни й фотозвіти — у межах строку компанії, без підтвердження
/// адміністратора. Строк сервер перевіряє за своїм часом у мить отримання. Правки йдуть під замком компанії: водночас надіслані
/// правка й рішення адміністратора інакше перезаписали б одне одного, а межі кількості фото можна було б обійти.
/// </summary>
[ApiController]
[Authorize]
public class WorkEditsController(
    ApplicationDbContext context,
    IFileStorage storage,
    ICurrentTenant tenant,
    NotificationSettings notifications) : ControllerBase
{
    private const string Expired = "Строк редагування минув: зверніться до адміністратора.";
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);

    private UserId Actor => new(User.GetUserId()!.Value);

    [HttpGet("edit-policy")]
    public async Task<ActionResult<EditPolicyDto>> GetPolicy(CancellationToken cancellationToken)
    {
        var policy = await PolicyAsync(cancellationToken);
        return Ok(new EditPolicyDto(policy.MaxDays, policy.CloseWorkingDay, policy.CloseHour));
    }

    [HttpPut("edit-policy")]
    [Authorize(Policy = Policies.CompanyAdmin)]
    public async Task<IActionResult> PutPolicy([FromBody] EditPolicyDto request, CancellationToken cancellationToken)
    {
        if (request.MaxDays is < 0 or > 366 || request.CloseWorkingDay is < 1 or > 15
            || request.CloseHour is < 0 or > 23)
            return BadRequest("Днів — 0–366, робочий день — 1–15, година — 0–23.");

        var company = tenant.CompanyId;
        var policy = await context.CompanyEditPolicies.FirstOrDefaultAsync(p => p.CompanyId == company,
            cancellationToken);
        if (policy is null)
        {
            policy = new CompanyEditPolicy { CompanyId = company };
            context.CompanyEditPolicies.Add(policy);
        }

        (policy.MaxDays, policy.CloseWorkingDay, policy.CloseHour) =
            (request.MaxDays, request.CloseWorkingDay, request.CloseHour);
        await context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    /// <summary>Зміна, додана вручну.</summary>
    [HttpPost("work-shifts/manual")]
    [RequireModule(ModuleNames.WorkTime)]
    public async Task<ActionResult<WorkShiftDto>> AddShift(
        [FromBody] SaveOwnShiftDto request, CancellationToken cancellationToken)
    {
        var locationId = new LocationId(request.LocationId ?? Guid.Empty);
        if (!await context.Locations.AnyAsync(l => l.Id == locationId, cancellationToken))
            return BadRequest("Об'єкт не знайдено.");
        using var transaction = await context.BeginTransactionAsync(cancellationToken);
        await context.LockAsync(CompanyLock.Name(tenant.CompanyId), cancellationToken);
        if (await RefusalAsync(null, request, cancellationToken) is { } refusal)
            return BadRequest(refusal);

        var shift = WorkShift.Start(Actor, locationId, request.StartedAt.ToUniversalTime(), null, null,
            WorkShiftSources.Manual, request.Reason.Trim());
        shift.ReplaceBreaks(Breaks(request));
        shift.End(request.EndedAt.ToUniversalTime(), null, null);
        context.WorkShifts.Add(shift);
        await context.SaveChangesAsync(cancellationToken);
        transaction.Commit();
        return Ok(WorkShiftDto.FromDomain(shift));
    }

    /// <summary>Свої початок, кінець і перерви.</summary>
    [AllowWhenRestricted]
    [HttpPatch("work-shifts/{id:guid}/own")]
    [RequireModule(ModuleNames.WorkTime)]
    public async Task<ActionResult<WorkShiftDto>> EditShift(
        Guid id, [FromBody] SaveOwnShiftDto request, CancellationToken cancellationToken)
    {
        var actor = Actor;
        using var transaction = await context.BeginTransactionAsync(cancellationToken);
        await context.LockAsync(CompanyLock.Name(tenant.CompanyId), cancellationToken);
        var shift = await context.WorkShifts.Include(s => s.Breaks)
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == actor, cancellationToken);
        if (shift is null) return NotFound();
        // Строк рахується від дати, яка вже записана: перенесенням у «свіжу» дату його не продовжити.
        if (await ExpiredAsync(shift.StartedAt, cancellationToken))
            return BadRequest(Expired);
        if (await RefusalAsync(id, request, cancellationToken) is { } refusal)
            return BadRequest(refusal);

        var oldMinutes = (int)shift.Worked(DateTime.UtcNow).TotalMinutes;
        var edit = shift.Correct(request.StartedAt.ToUniversalTime(), request.EndedAt.ToUniversalTime(),
            actor, request.Reason.Trim());
        context.WorkBreaks.RemoveRange(shift.Breaks);
        shift.ReplaceBreaks(Breaks(request));
        context.WorkBreaks.AddRange(shift.Breaks);
        edit.Measure(oldMinutes, (int)shift.Worked(DateTime.UtcNow).TotalMinutes);
        context.WorkShiftEdits.Add(edit);
        await context.SaveChangesAsync(cancellationToken);
        transaction.Commit();
        return Ok(WorkShiftDto.FromDomain(shift));
    }

    [AllowWhenRestricted]
    [HttpPatch("work-reports/{id:guid}")]
    [RequireModule(ModuleNames.WorkReport)]
    public async Task<IActionResult> EditReport(
        Guid id, [FromBody] EditWorkReportDto request, CancellationToken cancellationToken)
    {
        using var transaction = await context.BeginTransactionAsync(cancellationToken);
        await context.LockAsync(CompanyLock.Name(tenant.CompanyId), cancellationToken);
        var (report, refusal) = await OwnReportAsync(id, cancellationToken);
        if (report is null) return refusal!;
        var note = request.Note?.Trim() ?? "";
        if (note.Length is 0 or > 2000) return BadRequest("Опишіть виконану роботу.");

        context.WorkReportEdits.Add(new WorkReportEdit
        {
            ReportId = id,
            EditedBy = Actor.Value,
            OldNote = report.Note,
            NewNote = note
        });
        report.Edit(note, DateTime.UtcNow);
        await context.SaveChangesAsync(cancellationToken);
        transaction.Commit();
        return NoContent();
    }

    [AllowWhenRestricted]
    [HttpPost("work-reports/{id:guid}/photos")]
    [RequireModule(ModuleNames.WorkReport)]
    [ImageUpload]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> AddPhoto(
        Guid id, [FromForm] UploadDamagePhotoDto request, CancellationToken cancellationToken)
    {
        using var transaction = await context.BeginTransactionAsync(cancellationToken);
        await context.LockAsync(CompanyLock.Name(tenant.CompanyId), cancellationToken);
        var (report, refusal) = await OwnReportAsync(id, cancellationToken);
        if (report is null) return refusal!;
        if (request.File is not { Length: > 0 } upload
            || upload.ContentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) != true)
            return BadRequest("Додайте фото.");
        if (report.Photos.Count(p => p.RemovedAt is null) >= WorkReport.MaxPhotos)
            return BadRequest($"Не більше {WorkReport.MaxPhotos} фото.");
        // Прибрані фото лишаються в історії й на диску, тож і їх кількість обмежена.
        if (report.Photos.Count >= WorkReport.MaxPhotos * 5)
            return BadRequest($"Не більше {WorkReport.MaxPhotos * 5} фото.");

        var file = StoredFile.New(WorkReport.StoragePrefix(id), upload.FileName, upload.ContentType, upload.Length);
        await using var stream = upload.OpenReadStream();
        await storage.UploadAsync(stream, file.StorageKey, cancellationToken);
        context.Files.Add(file);
        var photo = WorkReportPhoto.New(id, file.Id, report.Photos.Count);
        context.WorkReportPhotos.Add(photo);
        context.WorkReportEdits.Add(new WorkReportEdit { ReportId = id, EditedBy = Actor.Value, PhotosAdded = 1 });
        report.Edit(report.Note, DateTime.UtcNow);
        await context.SaveChangesAsync(cancellationToken);
        transaction.Commit();
        return NoContent();
    }

    /// <summary>Прибране фото не стирається: лишається в історії.</summary>
    [AllowWhenRestricted]
    [HttpDelete("work-reports/{id:guid}/photos/{photoId:guid}")]
    [RequireModule(ModuleNames.WorkReport)]
    public async Task<IActionResult> RemovePhoto(Guid id, Guid photoId, CancellationToken cancellationToken)
    {
        using var transaction = await context.BeginTransactionAsync(cancellationToken);
        await context.LockAsync(CompanyLock.Name(tenant.CompanyId), cancellationToken);
        var (report, refusal) = await OwnReportAsync(id, cancellationToken);
        if (report is null) return refusal!;
        var photo = report.Photos.FirstOrDefault(p => p.Id == photoId && p.RemovedAt is null);
        if (photo is null) return NotFound();
        if (report.Photos.Count(p => p.RemovedAt is null) == 1)
            return BadRequest("У звіті має лишитися хоча б одне фото.");

        photo.Remove(DateTime.UtcNow);
        context.WorkReportEdits.Add(new WorkReportEdit { ReportId = id, EditedBy = Actor.Value, PhotosRemoved = 1 });
        report.Edit(report.Note, DateTime.UtcNow);
        await context.SaveChangesAsync(cancellationToken);
        transaction.Commit();
        return NoContent();
    }

    [HttpGet("work-reports/{id:guid}/edits")]
    [RequireModule(ModuleNames.WorkReport)]
    public async Task<ActionResult<IReadOnlyList<WorkReportEditDto>>> ReportEdits(
        Guid id, CancellationToken cancellationToken)
    {
        var owner = await context.WorkReports.AsNoTracking()
            .Where(r => r.Id == id).Select(r => r.UserId).FirstOrDefaultAsync(cancellationToken);
        if (owner is null || (!User.IsPrivileged() && owner != Actor)) return NotFound();

        var edits = await context.WorkReportEdits.AsNoTracking()
            .Where(e => e.ReportId == id).OrderBy(e => e.EditedAt).ToListAsync(cancellationToken);
        var ids = edits.Select(e => new UserId(e.EditedBy)).Distinct().ToList();
        var names = (await context.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName }).ToListAsync(cancellationToken))
            .ToDictionary(u => u.Id.Value, u => u.FullName);
        return Ok(edits.Select(e => new WorkReportEditDto(e.EditedAt, names.GetValueOrDefault(e.EditedBy),
            e.OldNote, e.NewNote, e.PhotosAdded, e.PhotosRemoved)).ToList());
    }

    private async Task<(WorkReport? Report, IActionResult? Refusal)> OwnReportAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var actor = Actor;
        var report = await context.WorkReports.Include(r => r.Photos)
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == actor, cancellationToken);
        if (report is null) return (null, NotFound());
        return await ExpiredAsync(report.OccurredAt, cancellationToken)
            ? (null, BadRequest(Expired))
            : (report, null);
    }

    private static List<(DateTime, DateTime)> Breaks(SaveOwnShiftDto request) =>
        (request.Breaks ?? []).Select(b => (b.StartedAt.ToUniversalTime(), b.EndedAt.ToUniversalTime())).ToList();

    private async Task<string?> RefusalAsync(
        Guid? shiftId, SaveOwnShiftDto request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Length > 500)
            return "Вкажіть причину.";
        var start = request.StartedAt.ToUniversalTime();
        var end = request.EndedAt.ToUniversalTime();
        if (end <= start) return "Кінець зміни має бути пізнішим за початок.";
        if (end > DateTime.UtcNow + ClockSkew) return "Час у майбутньому вказати не можна.";
        var breaks = Breaks(request).OrderBy(b => b.Item1).ToList();
        if (breaks.Any(b => b.Item2 <= b.Item1 || b.Item1 < start || b.Item2 > end)
            || breaks.Skip(1).Where((b, i) => b.Item1 < breaks[i].Item2).Any())
            return "Перерви мають бути в межах зміни й не перетинатися.";
        if (await ExpiredAsync(start, cancellationToken)) return Expired;

        var actor = Actor;
        var overlaps = await context.WorkShifts.AnyAsync(
            s => s.UserId == actor && s.Id != shiftId && s.StartedAt < end && (s.EndedAt == null || s.EndedAt > start),
            cancellationToken);
        return overlaps ? "Зміни не можуть перетинатися." : null;
    }

    private async Task<CompanyEditPolicy> PolicyAsync(CancellationToken cancellationToken)
    {
        var company = tenant.CompanyId;
        return await context.CompanyEditPolicies.AsNoTracking()
                   .FirstOrDefaultAsync(p => p.CompanyId == company, cancellationToken)
               ?? new CompanyEditPolicy { CompanyId = company };
    }

    private async Task<bool> ExpiredAsync(DateTime eventUtc, CancellationToken cancellationToken)
    {
        // Адміністратор редагує без строку.
        if (User.IsPrivileged()) return false;
        var zone = NotificationTime.Resolve(notifications.TimeZone);
        return DateTime.UtcNow > EditDeadline.For(eventUtc, await PolicyAsync(cancellationToken), zone);
    }
}
