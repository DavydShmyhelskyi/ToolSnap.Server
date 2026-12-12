using Domain.Models.ToolAssignments;

namespace Api.DTOs
{
    public record ToolAssignmentDto(
        Guid Id,
        Guid TakenDetectedToolId,
        Guid? ReturnedDetectedToolId,
        Guid ToolId,
        Guid UserId,
        Guid TakenLocationId,
        Guid? ReturnedLocationId,
        DateTime TakenAt,
        DateTime? ReturnedAt,
        DateTime? DueAt,
        bool IsOverdue,
        // Повернення з пошкодженням: позначка для історії, опис і фото.
        bool IsDamaged = false,
        string? DamageNote = null,
        Guid? DamagePhotoFileId = null,
        // Скасована помилкова видача: у статистиці це не повернення й не використання.
        DateTime? CancelledAt = null,
        Guid? CancelledByUserId = null,
        string? CancelReason = null)
    {
        public static ToolAssignmentDto FromDomain(ToolAssignment toolAssignment) =>
            new(
                toolAssignment.Id.Value,
                toolAssignment.TakenDetectedToolId.Value,
                toolAssignment.ReturnedDetectedToolId?.Value,
                toolAssignment.ToolId.Value,
                toolAssignment.UserId.Value,
                toolAssignment.TakenLocationId.Value,
                toolAssignment.ReturnedLocationId?.Value,
                toolAssignment.TakenAt,
                toolAssignment.ReturnedAt,
                toolAssignment.DueAt,
                toolAssignment.IsOverdue,
                toolAssignment.IsDamaged,
                toolAssignment.DamageNote,
                toolAssignment.DamagePhotoFileId?.Value,
                toolAssignment.CancelledAt,
                toolAssignment.CancelledByUserId?.Value,
                toolAssignment.CancelReason);
    }

    public record CreateToolAssignmentDto(
        Guid TakenDetectedToolId,
        Guid ToolId,
        Guid UserId,
        Guid TakenLocationId,
        DateTime? DueAt = null,
        EvidenceDto? Evidence = null);

    public record ReturnToolAssignmentDto(
        Guid ReturnedLocationId,
        Guid ReturnedDetectedToolId,
        // Повернення з пошкодженням: призначення закривається, а матеріальна
        // відповідальність лишається відкритим боргом.
        bool Damaged = false,
        decimal? CompensationAmount = null,
        string? DamageNote = null,
        EvidenceDto? Evidence = null);

    public record CreateToolAssignmentsBatchItemDto(
        Guid TakenDetectedToolId,
        Guid ToolId,
        Guid UserId,
        Guid LocationId,
        DateTime? DueAt = null);

    public record CreateToolAssignmentsBatchDto(
        IReadOnlyList<CreateToolAssignmentsBatchItemDto> Items,
        EvidenceDto? Evidence = null);

    public record ReturnToolAssignmentsBatchItemDto(
        Guid ToolAssignmentId,
        Guid LocationId,
        Guid ReturnedDetectedToolId,
        bool Damaged = false,
        string? DamageNote = null);

    /// <summary>Фото пошкодження надсилається multipart-ом.</summary>
    public class UploadDamagePhotoDto
    {
        public IFormFile File { get; set; } = default!;
    }

    public record ReturnToolAssignmentsBatchDto(
        IReadOnlyList<ReturnToolAssignmentsBatchItemDto> Items,
        EvidenceDto? Evidence = null);

    public record SetToolAssignmentDueDto(DateTime? DueAt);

    public record CancelToolAssignmentDto(string Reason);
}