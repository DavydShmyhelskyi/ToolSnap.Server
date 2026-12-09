using Domain.Models.ToolLiabilities;

namespace Api.DTOs
{
    public record ToolLiabilityDto(
        Guid Id,
        Guid? ToolId,
        Guid ToolAssignmentId,
        Guid UserId,
        decimal PriceAtAssignment,
        DateTime? AssignedAt,
        DateTime? ClosedAt,
        bool IsOpen,
        string Status,
        bool IsDebt,
        decimal? CompensationAmount,
        string? Note,
        DateTime CreatedAt,
        // Що повідомив працівник при поверненні - підстава для рішення.
        string? DamageNote,
        bool HasDamagePhoto,
        bool HasPendingClaim,
        ToolLiabilityClaimDto? Claim)
    {
        public static ToolLiabilityDto FromDomain(ToolLiability liability) =>
            new(
                liability.Id.Value,
                // Інструмент і час видачі - через призначення
                // (Include(x => x.ToolAssignment) у ToolLiabilityQueries).
                liability.ToolAssignment?.ToolId.Value,
                liability.ToolAssignmentId.Value,
                liability.UserId.Value,
                liability.PriceAtAssignment,
                liability.ToolAssignment?.TakenAt,
                liability.ClosedAt,
                liability.IsOpen,
                liability.Status.ToString(),
                liability.IsDebt,
                liability.CompensationAmount,
                liability.Note,
                liability.CreatedAt,
                liability.ToolAssignment?.DamageNote,
                liability.ToolAssignment?.DamagePhotoFileId is not null,
                liability.PendingClaim is not null,
                liability.LatestClaim is { } claim ? ToolLiabilityClaimDto.FromDomain(claim) : null);
    }

    /// <summary>Дзвіночок панелі: що чекає на адміністратора, разом з іменем працівника.</summary>
    public record ToolLiabilityAttentionDto(ToolLiabilityDto Liability, string? UserName)
    {
        public static ToolLiabilityAttentionDto FromDomain(ToolLiability liability) =>
            new(ToolLiabilityDto.FromDomain(liability), liability.User?.FullName);
    }

    public record ToolLiabilityClaimDto(
        Guid Id,
        string Description,
        string Status,
        DateTime SubmittedAt,
        DateTime? ResolvedAt,
        string? ResolutionNote,
        string? FileName,
        string? ContentType)
    {
        public static ToolLiabilityClaimDto FromDomain(ToolLiabilityClaim claim) =>
            new(
                claim.Id.Value,
                claim.Description,
                claim.Status.ToString(),
                claim.SubmittedAt,
                claim.ResolvedAt,
                claim.ResolutionNote,
                claim.Receipt?.OriginalName,
                claim.Receipt?.ContentType);
    }

    public record CreateToolLiabilityDto(Guid ToolAssignmentId, bool Lost, decimal? CompensationAmount, string? Note);

    public record UpdateToolLiabilityDto(decimal CompensationAmount, string? Note);

    public record RejectToolLiabilityDto(string? Note);

    public class SubmitToolLiabilityClaimDto
    {
        public string Description { get; set; } = string.Empty;
        public IFormFile File { get; set; } = default!;
    }

    public record InventoryStatsDto(decimal TotalValue, int ToolCount);

    public record WorkerOnHandsStatsDto(Guid UserId, decimal TotalValue, int ToolCount);

    public record WorkerDebtStatsDto(Guid UserId, decimal TotalDebt, int Count);

    public record MarkToolLiabilityDamagedDto(decimal? CompensationAmount, string? Note);

    public record MarkToolLiabilityLostDto(decimal? CompensationAmount, string? Note);

    public record CompensateToolLiabilityDto(decimal? Amount, string? Note);

    public record WriteOffToolLiabilityDto(string? Note);
}
