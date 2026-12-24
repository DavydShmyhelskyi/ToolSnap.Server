using Api.DTOs;
using Api.Security;
using Api.Services;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Common.Localization;
using Domain.Models.Developer;
using Domain.Models.Files;
using Domain.Models.Roles;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

/// <summary>«Запит розробнику» від власника компанії й адміністраторів; обидва бачать усі запити компанії.</summary>
[ApiController]
[Api.Security.NotInShowcase]
[Route("developer-requests")]
[Authorize(Policy = Policies.CompanyAdmin)]
public class DeveloperRequestsController(
    ApplicationDbContext context, IFileStorage storage, INotificationOutbox outbox,
    IUserLanguage languages) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DeveloperRequestDto>>> Get(CancellationToken cancellationToken)
    {
        var rows = await context.DeveloperRequests.AsNoTracking()
            .OrderByDescending(r => r.CreatedAt).Take(500).ToListAsync(cancellationToken);
        var names = (await context.Users.AsNoTracking().Select(u => new { u.Id, u.FullName })
                .ToListAsync(cancellationToken))
            .ToDictionary(u => u.Id.Value, u => u.FullName);
        return Ok(rows.Select(r => DeveloperRequestDto.FromDomain(r, null, names.GetValueOrDefault(r.AuthorUserId)))
            .ToList());
    }

    [HttpPost]
    [ImageUpload]
    [AllowWhenRestricted]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<DeveloperRequestDto>> Create(
        [FromForm] CreateDeveloperRequestDto request, CancellationToken cancellationToken)
    {
        if (!DeveloperRequestTypes.All.Contains(request.Type)) return BadRequest("Такого типу запиту немає.");
        if (string.IsNullOrWhiteSpace(request.Text) || request.Text.Length > 4000)
            return BadRequest("Опишіть запит.");

        var id = Guid.NewGuid();
        StoredFile? file = null;
        if (request.File is { Length: > 0 } upload)
        {
            if (upload.ContentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) != true)
                return BadRequest("Додати можна лише фото чи скріншот.");
            file = StoredFile.New(DeveloperRequest.StoragePrefix(id), upload.FileName, upload.ContentType, upload.Length);
            await using var stream = upload.OpenReadStream();
            await storage.UploadAsync(stream, file.StorageKey, cancellationToken);
            context.Files.Add(file);
        }

        var row = new DeveloperRequest
        {
            Id = id,
            AuthorUserId = User.GetUserId()!.Value,
            Type = request.Type,
            Text = request.Text.Trim(),
            FileId = file?.Id
        };
        context.DeveloperRequests.Add(row);
        await context.SaveChangesAsync(cancellationToken);
        await NotifyDevelopersAsync(row, cancellationToken);
        return Ok(DeveloperRequestDto.FromDomain(row, null, null));
    }

    [HttpGet("{id:guid}/file")]
    public async Task<IActionResult> File(Guid id, CancellationToken cancellationToken)
    {
        var file = await context.DeveloperRequests.AsNoTracking()
            .Where(r => r.Id == id).Select(r => r.File).FirstOrDefaultAsync(cancellationToken);
        return file is null
            ? NotFound()
            : File(await storage.ReadAsync(file.StorageKey, cancellationToken), file.ContentType, file.OriginalName);
    }

    /// <summary>Push тим розробникам, які ввійшли в мобільному застосунку.</summary>
    private async Task NotifyDevelopersAsync(DeveloperRequest row, CancellationToken cancellationToken)
    {
        var developers = await context.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.IsActive && u.Role!.Title == RoleNames.AppDeveloper)
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);
        foreach (var developer in developers)
        {
            var language = await languages.OfAsync(developer, cancellationToken);
            await outbox.EnqueueAsync(developer, "developer_request", $"devreq:{row.Id}:{developer.Value}", row.Id,
                NotificationTexts.DeveloperRequestTitle(language, row.Type == "urgent"),
                row.Text.Length > 120 ? row.Text[..120] : row.Text, "/notifications", cancellationToken);
        }
    }
}
