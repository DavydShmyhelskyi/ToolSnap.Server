namespace Domain.Models.Modules;

/// <summary>Додаткові модулі, які компанія вмикає окремо від обліку інструментів.</summary>
public static class ModuleNames
{
    public const string WorkTime = "work_time";
    public const string WorkReport = "work_report";
    public const string ToolRental = "tool_rental";

    public static readonly IReadOnlyList<string> All = [WorkTime, WorkReport, ToolRental];

    public static bool IsKnown(string? module) => module is not null && All.Contains(module);
}

/// <summary>
/// Увімкнений модуль компанії. Рядок є — модуль діє; вимкнення прибирає рядок, а дані
/// самого модуля лишаються й повертаються, коли його ввімкнуть знову.
/// </summary>
public class CompanyModule : ITenantOwned
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; set; }
    public string Module { get; private set; }
    public DateTime EnabledAt { get; private set; }
    public Guid? EnabledBy { get; private set; }

    private CompanyModule(Guid id, string module, DateTime enabledAt, Guid? enabledBy)
    {
        Id = id;
        Module = module;
        EnabledAt = enabledAt;
        EnabledBy = enabledBy;
    }

    public static CompanyModule New(Guid companyId, string module, Guid? enabledBy) =>
        new(Guid.NewGuid(), module, DateTime.UtcNow, enabledBy) { CompanyId = companyId };
}
