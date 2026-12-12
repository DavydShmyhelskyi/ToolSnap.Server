namespace Domain.Models.Damage;

public static class DamageSeverities
{
    public const string Minor = "minor";
    public const string Partial = "partial";
    public const string Broken = "broken";
    public static readonly IReadOnlyList<string> All = [Minor, Partial, Broken];
}

public static class DamageTypes
{
    public const string ToolDamage = "damage";
    public const string Accident = "accident";
    public static readonly IReadOnlyList<string> Vehicle = ["failure", Accident, "engine", "tires", "other"];
}

/// <summary>Де подано репорт: від цього залежить, на кому зламалося.</summary>
public static class DamageStages
{
    public const string Card = "card";
    public const string Take = "take";
    public const string Return = "return";
    public const string Accept = "accept";
    public static readonly IReadOnlyList<string> All = [Card, Take, Return, Accept];
}

public static class DamageStatuses
{
    public const string New = "new";
    public const string Checking = "checking";
    public const string Repair = "repair";
    public const string Closed = "closed";
    public const string Rejected = "rejected";
    public static readonly IReadOnlyList<string> All = [New, Checking, Repair, Closed, Rejected];

    /// <summary>Рішення про оплату ще не ухвалене.</summary>
    public static readonly IReadOnlyList<string> Undecided = [New, Checking];
}

public static class DamagePayers
{
    public const string Worker = "worker";
    public const string Company = "company";
    public const string Insurance = "insurance";
    public static readonly IReadOnlyList<string> All = [Worker, Company, Insurance];
}

/// <summary>
/// Репорт про пошкодження — спільний для інструмента й техніки. Фото — у фотосесії.
/// Сам по собі боргу не створює: хто платить і скільки, вирішує адміністратор.
/// </summary>
public class DamageReport : ITenantOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid? ToolId { get; init; }
    public Guid? VehicleId { get; init; }

    /// <summary>Видача чи закріплення, під час якого зламалося.</summary>
    public Guid? AssignmentId { get; init; }

    /// <summary>На кому зламалося; <c>null</c> — раніше ніхто не брав.</summary>
    public Guid? ResponsibleUserId { get; init; }

    public required Guid ReportedByUserId { get; init; }
    public required string Stage { get; init; }
    public required string Type { get; init; }
    public required string Severity { get; init; }
    public required string Description { get; init; }
    public string? Place { get; init; }
    public decimal? Usage { get; init; }
    public DateTime OccurredAt { get; init; } = DateTime.UtcNow;
    public DateTime ReportedAt { get; init; } = DateTime.UtcNow;
    public Guid? PhotoSessionId { get; init; }

    public string Status { get; set; } = DamageStatuses.New;
    public decimal? RepairCost { get; set; }
    public string? Payer { get; set; }

    /// <summary>Скільки має сплатити працівник.</summary>
    public decimal? Amount { get; set; }

    public DateTime? PaidAt { get; set; }
    public DateTime? DecidedAt { get; set; }
    public Guid? DecidedByUserId { get; set; }
    public string? DecisionNote { get; set; }
    public Guid? MaintenanceId { get; set; }
    public Guid? LiabilityId { get; set; }
    public Guid? InvoiceFileId { get; set; }
}

/// <summary>Працівник знав про пошкодження й усе одно взяв.</summary>
public class DamageAcknowledgement : ITenantOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public required Guid ReportId { get; init; }
    public required Guid UserId { get; init; }
    public DateTime At { get; init; } = DateTime.UtcNow;
}

public static class ContourSides
{
    public const string Any = "any";
    public static readonly IReadOnlyList<string> Vehicle = ["front", "back", "left", "right"];
}

/// <summary>Контур-підказка для камери зі спільної бібліотеки (поповнює лише розробник).</summary>
public class Contour
{
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary><c>vehicle</c> або <c>tool</c>.</summary>
    public required string Kind { get; init; }

    public required string Title { get; set; }

    /// <summary>Сторона техніки або <c>any</c>.</summary>
    public required string Side { get; set; }

    /// <summary>Атрибут <c>d</c> лінійного SVG у полі 100×60.</summary>
    public required string Path { get; set; }

    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
}

/// <summary>Вибраний компанією контур: сторона категорії техніки або тип інструмента.</summary>
public class ContourChoice : ITenantOwned
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid? VehicleCategoryId { get; init; }
    public Guid? ToolTypeId { get; init; }
    public required string Side { get; init; }
    public required Guid ContourId { get; set; }
}

/// <summary>Обов'язкові сторони для категорії техніки (типово чотири й панель).</summary>
public class VehiclePhotoRule : ITenantOwned
{
    public const string Dashboard = "dashboard";
    public static readonly IReadOnlyList<string> Allowed = ["front", "back", "left", "right", Dashboard];

    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public required Guid VehicleCategoryId { get; init; }

    /// <summary>Сторони через кому.</summary>
    public required string Sides { get; set; }
}
