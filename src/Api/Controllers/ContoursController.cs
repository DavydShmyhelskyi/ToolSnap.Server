using System.Text.RegularExpressions;
using Api.DTOs;
using Api.Security;
using Domain.Models.Damage;
using Domain.Models.ToolInfo;
using Domain.Models.Vehicles;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Configurations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

/// <summary>Бібліотека контурів (поповнює розробник) і вибір компанії.</summary>
[ApiController]
[Route("contours")]
[Authorize]
public partial class ContoursController(ApplicationDbContext context) : ControllerBase
{
    [GeneratedRegex(@"^[MLCZ0-9 .\-]+$")]
    private static partial Regex PathData();

    [HttpGet]
    public async Task<ActionResult<ContourSetDto>> Get(CancellationToken cancellationToken)
        => Ok(await SetAsync(context, cancellationToken));

    public static async Task<ContourSetDto> SetAsync(ApplicationDbContext context, CancellationToken cancellationToken)
    {
        var contours = await context.Contours.AsNoTracking().OrderBy(c => c.Kind).ThenBy(c => c.Title)
            .ThenBy(c => c.Side).ToListAsync(cancellationToken);
        var choices = await context.ContourChoices.AsNoTracking().ToListAsync(cancellationToken);
        var rules = await context.VehiclePhotoRules.AsNoTracking().ToListAsync(cancellationToken);
        var effective = choices
            .Select(c => new ContourChoiceDto(c.VehicleCategoryId, c.ToolTypeId, c.Side, c.ContourId))
            .ToList();

        // Без вибору компанії камера й панель показують силует типу, а не порожню рамку.
        var library = contours.Select(c => c.Id).ToHashSet();
        foreach (var type in await context.ToolTypes.AsNoTracking().ToListAsync(cancellationToken))
            if (choices.All(c => c.ToolTypeId != type.Id.Value)
                && BuiltInContours.DefaultFor("tool", type.Title, ContourSides.Any) is { } tool
                && library.Contains(tool))
                effective.Add(new ContourChoiceDto(null, type.Id.Value, ContourSides.Any, tool, true));
        foreach (var category in await context.VehicleCategories.AsNoTracking().ToListAsync(cancellationToken))
            foreach (var side in ContourSides.Vehicle)
                if (!choices.Any(c => c.VehicleCategoryId == category.Id.Value && c.Side == side)
                    && BuiltInContours.DefaultFor("vehicle", category.Title, side) is { } vehicle
                    && library.Contains(vehicle))
                    effective.Add(new ContourChoiceDto(category.Id.Value, null, side, vehicle, true));

        return new ContourSetDto(
            contours.Select(ContourDto.FromDomain).ToList(),
            effective,
            rules.Select(r => new VehiclePhotoRuleDto(r.VehicleCategoryId, r.Sides.Split(','))).ToList());
    }

    [HttpPost]
    [Authorize(Policy = Policies.AppDeveloper)]
    public async Task<ActionResult<ContourDto>> Create(
        [FromBody] SaveContourDto request, CancellationToken cancellationToken)
    {
        var sideOk = request.Kind == "vehicle"
            ? ContourSides.Vehicle.Contains(request.Side)
            : request.Kind == "tool" && request.Side == ContourSides.Any;
        if (!sideOk || string.IsNullOrWhiteSpace(request.Title) || request.Title.Length > 100)
            return BadRequest("Вкажіть вид, назву й сторону контуру.");
        if (request.Path is null || request.Path.Length > 4000 || !PathData().IsMatch(request.Path))
            return BadRequest("Контур — лише команди M, L, C, Z з абсолютними координатами.");

        var contour = new Contour
        {
            Kind = request.Kind,
            Title = request.Title.Trim(),
            Side = request.Side,
            Path = request.Path.Trim()
        };
        context.Contours.Add(contour);
        await context.SaveChangesAsync(cancellationToken);
        return Ok(ContourDto.FromDomain(contour));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.AppDeveloper)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await context.Contours.Where(c => c.Id == id).ExecuteDeleteAsync(cancellationToken);
        return NoContent();
    }

    [HttpPut("vehicle-categories/{categoryId:guid}")]
    [Authorize(Policy = Policies.CompanyAdmin)]
    public async Task<IActionResult> SetCategory(
        Guid categoryId, [FromBody] SetCategoryContoursDto request, CancellationToken cancellationToken)
    {
        var id = new VehicleCategoryId(categoryId);
        if (!await context.VehicleCategories.AnyAsync(c => c.Id == id, cancellationToken)) return NotFound();

        if (request.Sides is { } sides)
        {
            if (sides.Count == 0 || sides.Any(s => !VehiclePhotoRule.Allowed.Contains(s)))
                return BadRequest("Виберіть обов'язкові сторони.");
            var joined = string.Join(',', VehiclePhotoRule.Allowed.Where(sides.Contains));
            var rule = await context.VehiclePhotoRules.FirstOrDefaultAsync(
                r => r.VehicleCategoryId == categoryId, cancellationToken);
            if (rule is null)
                context.VehiclePhotoRules.Add(new VehiclePhotoRule { VehicleCategoryId = categoryId, Sides = joined });
            else
                rule.Sides = joined;
        }

        foreach (var (side, contourId) in request.Contours ?? new Dictionary<string, Guid?>())
        {
            if (!ContourSides.Vehicle.Contains(side)) return BadRequest("Невідома сторона.");
            var choice = await context.ContourChoices.FirstOrDefaultAsync(
                c => c.VehicleCategoryId == categoryId && c.Side == side, cancellationToken);
            if (!await ApplyAsync(choice, contourId, "vehicle",
                    () => new ContourChoice { VehicleCategoryId = categoryId, Side = side, ContourId = contourId!.Value },
                    cancellationToken))
                return BadRequest("Такого контуру немає.");
        }

        await context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPut("tool-types/{toolTypeId:guid}")]
    [Authorize(Policy = Policies.CompanyAdmin)]
    public async Task<IActionResult> SetToolType(
        Guid toolTypeId, [FromBody] SetToolTypeContourDto request, CancellationToken cancellationToken)
    {
        var id = new ToolTypeId(toolTypeId);
        if (!await context.ToolTypes.AnyAsync(t => t.Id == id, cancellationToken)) return NotFound();

        var choice = await context.ContourChoices.FirstOrDefaultAsync(
            c => c.ToolTypeId == toolTypeId, cancellationToken);
        if (!await ApplyAsync(choice, request.ContourId, "tool",
                () => new ContourChoice
                { ToolTypeId = toolTypeId, Side = ContourSides.Any, ContourId = request.ContourId!.Value },
                cancellationToken))
            return BadRequest("Такого контуру немає.");

        await context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private async Task<bool> ApplyAsync(ContourChoice? current, Guid? contourId, string kind,
        Func<ContourChoice> create, CancellationToken cancellationToken)
    {
        if (contourId is null)
        {
            if (current is not null) context.ContourChoices.Remove(current);
            return true;
        }

        if (!await context.Contours.AnyAsync(c => c.Id == contourId && c.Kind == kind, cancellationToken))
            return false;
        if (current is null) context.ContourChoices.Add(create());
        else current.ContourId = contourId.Value;
        return true;
    }
}
