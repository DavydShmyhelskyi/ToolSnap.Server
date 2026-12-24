using Application.Common.Interfaces.Services;
using Domain.Models.Damage;

namespace Api.DTOs;

public record DamageReportDto(
    Guid Id, Guid? ToolId, Guid? VehicleId, Guid? AssignmentId, Guid? ResponsibleUserId, Guid ReportedByUserId,
    string Stage, string Type, string Severity, string Description, string? Place, decimal? Usage,
    DateTime OccurredAt, DateTime ReportedAt, Guid? PhotoSessionId, string Status, decimal? RepairCost,
    string? Payer, decimal? Amount, DateTime? PaidAt, DateTime? DecidedAt, string? DecisionNote,
    Guid? MaintenanceId, bool HasInvoice)
{
    public static DamageReportDto FromDomain(DamageReport r) => new(
        r.Id, r.ToolId, r.VehicleId, r.AssignmentId, r.ResponsibleUserId, r.ReportedByUserId, r.Stage, r.Type,
        r.Severity, r.Description, r.Place, r.Usage, r.OccurredAt, r.ReportedAt, r.PhotoSessionId, r.Status,
        r.RepairCost, r.Payer, r.Amount, r.PaidAt, r.DecidedAt, r.DecisionNote, r.MaintenanceId,
        r.InvoiceFileId is not null);

    /// <summary>
    /// Те саме для <paramref name="viewer"/>: чужий борг і рішення бачать лише керівники, автор репорту
    /// та відповідальний. Решта працівників отримують попередження про несправність без грошей.
    /// </summary>
    public static DamageReportDto ForViewer(DamageReport r, Guid viewer, bool privileged) =>
        privileged || r.ReportedByUserId == viewer || r.ResponsibleUserId == viewer
            ? FromDomain(r)
            : FromDomain(r) with
            {
                RepairCost = null,
                Payer = null,
                Amount = null,
                PaidAt = null,
                DecisionNote = null,
                HasInvoice = false
            };
}

public record DamageReportDetailsDto(
    DamageReportDto Report, string? ResponsibleName, string? ReporterName, decimal? ItemPrice,
    DateTime? ItemCreatedAt, double HeldHours, IReadOnlyList<DamageChainLink> Chain,
    IReadOnlyList<Guid> AcknowledgedBy);

public record ContourDto(Guid Id, string Kind, string Title, string Side, string Path)
{
    public static ContourDto FromDomain(Contour c) => new(c.Id, c.Kind, c.Title, c.Side, c.Path);
}

public record SaveContourDto(string Kind, string Title, string Side, string Path);

/// <param name="IsDefault">Компанія нічого не вибирала: це силует, типовий для назви типу.</param>
public record ContourChoiceDto(
    Guid? VehicleCategoryId, Guid? ToolTypeId, string Side, Guid ContourId, bool IsDefault = false);

public record VehiclePhotoRuleDto(Guid VehicleCategoryId, IReadOnlyList<string> Sides);

/// <summary>Бібліотека й вибір компанії: телефон зберігає це для роботи без мережі.</summary>
public record ContourSetDto(
    IReadOnlyList<ContourDto> Contours, IReadOnlyList<ContourChoiceDto> Choices,
    IReadOnlyList<VehiclePhotoRuleDto> Rules);

public record SetCategoryContoursDto(IReadOnlyList<string>? Sides, IReadOnlyDictionary<string, Guid?>? Contours);

public record SetToolTypeContourDto(Guid? ContourId);
