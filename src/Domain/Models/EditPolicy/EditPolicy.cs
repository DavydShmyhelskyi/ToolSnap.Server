namespace Domain.Models.EditPolicy;

/// <summary>
/// Доки працівник сам редагує зміни й фотозвіти (одні правила на компанію). Далі — лише адміністратор.
/// </summary>
public class CompanyEditPolicy
{
    public Guid CompanyId { get; init; }

    /// <summary>Не пізніше ніж стільки днів від дати події.</summary>
    public int MaxDays { get; set; } = 7;

    /// <summary>Період (місяць) закривається в цей робочий день наступного місяця.</summary>
    public int CloseWorkingDay { get; set; } = 1;

    /// <summary>Година закриття за київським часом.</summary>
    public int CloseHour { get; set; } = 9;
}

/// <summary>Журнал правок фотозвіту: хто, коли, було → стало.</summary>
public class WorkReportEdit
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid ReportId { get; init; }
    public required Guid EditedBy { get; init; }
    public DateTime EditedAt { get; init; } = DateTime.UtcNow;
    public string? OldNote { get; init; }
    public string? NewNote { get; init; }
    public int PhotosAdded { get; init; }
    public int PhotosRemoved { get; init; }
}
