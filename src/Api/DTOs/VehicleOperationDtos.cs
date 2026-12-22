using Domain.Models.Vehicles;

namespace Api.DTOs
{
    // --- закріплення -------------------------------------------------------
    public record VehicleAssignmentDto(
        Guid Id,
        Guid VehicleId,
        Guid UserId,
        Guid TakenLocationId,
        Guid? ReturnedLocationId,
        DateTime TakenAt,
        DateTime? ReturnedAt,
        DateTime? DueAt,
        bool IsOverdue)
    {
        public static VehicleAssignmentDto FromDomain(VehicleAssignment assignment)
            => new(
                assignment.Id.Value,
                assignment.VehicleId.Value,
                assignment.UserId.Value,
                assignment.TakenLocationId.Value,
                assignment.ReturnedLocationId?.Value,
                assignment.TakenAt,
                assignment.ReturnedAt,
                assignment.DueAt,
                assignment.IsOverdue);
    }

    public record CreateVehicleAssignmentDto(Guid VehicleId, Guid UserId, Guid TakenLocationId, DateTime? DueAt,
        EvidenceDto? Evidence = null);
    public record ReturnVehicleAssignmentDto(Guid ReturnedLocationId, EvidenceDto? Evidence = null);
    public record SetVehicleAssignmentDueDto(DateTime? DueAt);

    // --- передачі ----------------------------------------------------------
    public record VehicleTransferDto(
        Guid Id,
        Guid VehicleAssignmentId,
        Guid? VehicleId,
        Guid FromUserId,
        Guid ToUserId,
        string Status,
        DateTime InitiatedAt,
        DateTime? RespondedAt)
    {
        // Техніка - через закріплення (Include(t => t.Assignment)).
        public static VehicleTransferDto FromDomain(VehicleTransfer transfer)
            => new(
                transfer.Id.Value,
                transfer.VehicleAssignmentId.Value,
                transfer.Assignment?.VehicleId.Value,
                transfer.FromUserId.Value,
                transfer.ToUserId.Value,
                transfer.Status.ToString(),
                transfer.InitiatedAt,
                transfer.RespondedAt);
    }

    public record InitiateVehicleTransferDto(Guid VehicleId, Guid FromUserId, Guid ToUserId);
    public record RespondToVehicleTransferDto(Guid ResponderUserId, EvidenceDto? Evidence = null);
    public record CancelVehicleTransferDto(Guid InitiatorUserId);

    // --- зчіпки ------------------------------------------------------------
    public record VehicleCouplingDto(
        Guid Id,
        Guid TractorVehicleId,
        Guid TrailerVehicleId,
        DateTime CoupledAt,
        DateTime? UncoupledAt,
        bool IsActive)
    {
        public static VehicleCouplingDto FromDomain(VehicleCoupling coupling)
            => new(
                coupling.Id.Value,
                coupling.TractorVehicleId.Value,
                coupling.TrailerVehicleId.Value,
                coupling.CoupledAt,
                coupling.UncoupledAt,
                coupling.IsActive);
    }

    public record CoupleVehiclesDto(Guid TractorVehicleId, Guid TrailerVehicleId);

    // --- ТО і ремонт -------------------------------------------------------
    public record VehicleMaintenanceDto(
        Guid Id,
        Guid VehicleId,
        string Kind,
        DateTime PerformedAt,
        int? UsageAtEvent,
        decimal Cost,
        string? Note,
        DateTime? NextDueAt,
        int? NextDueUsage,
        DateTime CreatedAt)
    {
        public static VehicleMaintenanceDto FromDomain(VehicleMaintenance maintenance)
            => new(
                maintenance.Id.Value,
                maintenance.VehicleId.Value,
                maintenance.Kind.ToString(),
                maintenance.PerformedAt,
                maintenance.UsageAtEvent,
                maintenance.Cost,
                maintenance.Note,
                maintenance.NextDueAt,
                maintenance.NextDueUsage,
                maintenance.CreatedAt);
    }

    public record CreateVehicleMaintenanceDto(
        Guid VehicleId,
        VehicleMaintenanceKind Kind,
        DateTime PerformedAt,
        decimal Cost,
        int? UsageAtEvent,
        string? Note,
        DateTime? NextDueAt,
        int? NextDueUsage);

    public record UpdateVehicleMaintenanceDto(
        VehicleMaintenanceKind Kind,
        DateTime PerformedAt,
        decimal Cost,
        int? UsageAtEvent,
        string? Note,
        DateTime? NextDueAt,
        int? NextDueUsage);

    // --- документи ---------------------------------------------------------
    public record VehicleDocumentDto(
        Guid Id,
        Guid VehicleId,
        Guid VehicleDocumentTypeId,
        string? Number,
        DateTime? ValidFrom,
        DateTime? ValidTo,
        Guid? FileId,
        bool IsExpired)
    {
        public static VehicleDocumentDto FromDomain(VehicleDocument document)
            => new(
                document.Id.Value,
                document.VehicleId.Value,
                document.VehicleDocumentTypeId.Value,
                document.Number,
                document.ValidFrom,
                document.ValidTo,
                document.FileId?.Value,
                document.IsExpired);
    }

    public record CreateVehicleDocumentDto(
        Guid VehicleId,
        Guid VehicleDocumentTypeId,
        string? Number,
        DateTime? ValidFrom,
        DateTime? ValidTo);

    public record UpdateVehicleDocumentDto(
        Guid VehicleDocumentTypeId,
        string? Number,
        DateTime? ValidFrom,
        DateTime? ValidTo);

    // --- заправки ----------------------------------------------------------
    public record FuelLogDto(
        Guid Id,
        Guid VehicleId,
        Guid UserId,
        string FuelKind,
        decimal Liters,
        decimal Amount,
        int? UsageAtEvent,
        Guid ReceiptFileId,
        string Status,
        string? Note,
        DateTime FueledAt,
        Guid? ApprovedBy,
        DateTime? ApprovedAt)
    {
        public static FuelLogDto FromDomain(FuelLog log)
            => new(
                log.Id.Value,
                log.VehicleId.Value,
                log.UserId.Value,
                log.FuelKind.ToString(),
                log.Liters,
                log.Amount,
                log.UsageAtEvent,
                log.ReceiptFileId.Value,
                log.Status.ToString(),
                log.Note,
                log.FueledAt,
                log.ApprovedBy?.Value,
                log.ApprovedAt);
    }

    /// <summary>Заправка вноситься multipart-ом: дані + фото чека.</summary>
    public class CreateFuelLogDto
    {
        public Guid VehicleId { get; set; }
        public Guid UserId { get; set; }
        public FuelKind FuelKind { get; set; }
        public decimal Liters { get; set; }
        public decimal Amount { get; set; }
        public int? UsageAtEvent { get; set; }
        public DateTime? FueledAt { get; set; }
        public string? Note { get; set; }
        public IFormFile File { get; set; } = default!;
    }

    public record ReviewFuelLogDto(string? Note);

    /// <summary>Зведення для дашборда адмінки.</summary>
    public record VehicleFleetStatsDto(
        int TotalVehicles,
        int AssignedVehicles,
        int OverdueAssignments,
        decimal FleetValue,
        int PendingFuelLogs,
        decimal FuelCostThisMonth,
        int ExpiringDocuments,
        int MaintenanceDueSoon,
        IReadOnlyList<FuelMonthDto> FuelByMonth);

    /// <summary>Підтверджені витрати на пальне за місяць (перше число, UTC).</summary>
    public record FuelMonthDto(DateOnly Month, decimal Amount);
}
