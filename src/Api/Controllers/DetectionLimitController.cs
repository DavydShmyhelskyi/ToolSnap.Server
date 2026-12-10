using Api.Security;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

public record DetectionLimitDto(int DailyLimit);

public record CompanyDetectionLimitDto(Guid CompanyId, string Name, int? DailyLimit, int EffectiveLimit);

/// <summary>
/// Денний ліміт розпізнавань (рішення 2). Лише <c>appdeveloper</c>; він бачить ідентифікатор і
/// назву компанії та її окремий ліміт — жодних інших даних компанії.
/// </summary>
[ApiController]
[Route("system/detection-limit")]
[Authorize(Policy = Policies.AppDeveloper)]
public class DetectionLimitController(IDetectionLimits limits, ITenantControl tenant) : ControllerBase
{
    public const int MaxDailyLimit = 100_000;

    [HttpGet]
    public async Task<ActionResult<DetectionLimitDto>> Get(CancellationToken cancellationToken)
        => new DetectionLimitDto(await limits.SystemDefaultAsync(cancellationToken));

    [HttpPut]
    public async Task<ActionResult<DetectionLimitDto>> Put(DetectionLimitDto request, CancellationToken cancellationToken)
    {
        if (Invalid(request.DailyLimit) is { } error) return error;
        await limits.SetSystemDefaultAsync(request.DailyLimit, cancellationToken);
        return new DetectionLimitDto(request.DailyLimit);
    }

    [HttpGet("companies")]
    public async Task<ActionResult<IReadOnlyList<CompanyDetectionLimitDto>>> Companies(CancellationToken cancellationToken)
    {
        // Список компаній — системний: ізоляцію за компанією токена знято, але читаються
        // лише ідентифікатор і назва.
        tenant.DisableIsolation();
        var system = await limits.SystemDefaultAsync(cancellationToken);
        var rows = await limits.CompaniesAsync(cancellationToken);
        return rows.Select(r => new CompanyDetectionLimitDto(r.CompanyId, r.Name, r.DailyLimit, r.DailyLimit ?? system))
            .ToList();
    }

    [HttpGet("companies/{companyId:guid}")]
    public async Task<ActionResult<CompanyDetectionLimitDto>> GetCompany(Guid companyId, CancellationToken cancellationToken)
    {
        tenant.DisableIsolation();
        var row = (await limits.CompaniesAsync(cancellationToken)).FirstOrDefault(r => r.CompanyId == companyId);
        if (row is null) return NotFound();
        var system = await limits.SystemDefaultAsync(cancellationToken);
        return new CompanyDetectionLimitDto(row.CompanyId, row.Name, row.DailyLimit, row.DailyLimit ?? system);
    }

    [HttpPut("companies/{companyId:guid}")]
    public async Task<ActionResult<DetectionLimitDto>> PutCompany(Guid companyId, DetectionLimitDto request,
        CancellationToken cancellationToken)
    {
        if (Invalid(request.DailyLimit) is { } error) return error;
        tenant.DisableIsolation();
        if (!await limits.CompanyExistsAsync(companyId, cancellationToken)) return NotFound();
        await limits.SetCompanyAsync(companyId, request.DailyLimit, cancellationToken);
        return new DetectionLimitDto(request.DailyLimit);
    }

    /// <summary>Прибирає окреме значення: діє системне.</summary>
    [HttpDelete("companies/{companyId:guid}")]
    public async Task<IActionResult> DeleteCompany(Guid companyId, CancellationToken cancellationToken)
    {
        tenant.DisableIsolation();
        return await limits.RemoveCompanyAsync(companyId, cancellationToken) ? NoContent() : NotFound();
    }

    private BadRequestObjectResult? Invalid(int value)
        => value is < 0 or > MaxDailyLimit
            ? BadRequest(new { error = $"Ліміт має бути від 0 до {MaxDailyLimit}." })
            : null;
}
