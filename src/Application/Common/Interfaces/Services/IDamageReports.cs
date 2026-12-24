using Domain.Models.Damage;

namespace Application.Common.Interfaces.Services;

public record NewDamageReport
{
    public Guid? ToolId { get; init; }
    public Guid? VehicleId { get; init; }
    public required string Stage { get; init; }
    public string? Type { get; init; }
    public required string Severity { get; init; }
    public required string Description { get; init; }
    public string? Place { get; init; }
    public decimal? Usage { get; init; }
    public DateTime? OccurredAt { get; init; }
    public Guid? PhotoSessionId { get; init; }
}

public record DamageDecision
{
    public required string Status { get; init; }
    public string? Payer { get; init; }
    public decimal? Amount { get; init; }
    public decimal? RepairCost { get; init; }
    public string? Note { get; init; }
    public Guid? MaintenanceId { get; init; }
    public bool Paid { get; init; }
}

public record DamageChainLink(
    Guid AssignmentId, Guid UserId, string? UserName, DateTime TakenAt, DateTime? ReturnedAt,
    Guid? TakePhotoSessionId, Guid? ReturnPhotoSessionId);

public record DamageReportDetails(
    DamageReport Report, string? ResponsibleName, string? ReporterName, decimal? ItemPrice,
    DateTime? ItemCreatedAt, double HeldHours, IReadOnlyList<DamageChainLink> Chain,
    IReadOnlyList<Guid> AcknowledgedBy);

/// <summary>Репорти про пошкодження інструмента й техніки.</summary>
public interface IDamageReports
{
    /// <returns>Репорт або текст відмови.</returns>
    Task<(DamageReport? Report, string? Refusal)> CreateAsync(
        Guid actorId, bool privileged, NewDamageReport input, CancellationToken cancellationToken);

    /// <returns>(null, null) — такого репорту немає.</returns>
    Task<(DamageReport? Report, string? Refusal)> DecideAsync(
        Guid id, Guid adminId, DamageDecision decision, CancellationToken cancellationToken);

    /// <summary>Чи ухвалено вже рішення за репортом про пошкодження цієї видачі.</summary>
    Task<bool> IsDecidedAsync(Guid toolAssignmentId, CancellationToken cancellationToken);

    Task<bool> AcknowledgeAsync(Guid reportId, Guid userId, CancellationToken cancellationToken);

    /// <summary>Адміністратор бачить усі; працівник — свої (подані ним чи на нього).</summary>
    Task<IReadOnlyList<DamageReport>> ListAsync(Guid actorId, bool privileged, CancellationToken cancellationToken);

    /// <summary>Невирішені та ті, що в ремонті: попередження тому, хто бере.</summary>
    Task<IReadOnlyList<DamageReport>> OpenAsync(CancellationToken cancellationToken);

    Task<DamageReportDetails?> DetailsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Останні, хто тримав інструмент.</summary>
    Task<IReadOnlyList<DamageChainLink>> HoldersAsync(Guid toolId, int take, CancellationToken cancellationToken);
}
