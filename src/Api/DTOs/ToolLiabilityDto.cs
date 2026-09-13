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
        DateTime CreatedAt)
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
                liability.CreatedAt);
    }

    public record InventoryStatsDto(decimal TotalValue, int ToolCount);

    public record WorkerOnHandsStatsDto(Guid UserId, decimal TotalValue, int ToolCount);

    public record WorkerDebtStatsDto(Guid UserId, decimal TotalDebt, int Count);

    public record MarkToolLiabilityDamagedDto(decimal? CompensationAmount, string? Note);

    public record MarkToolLiabilityLostDto(decimal? CompensationAmount, string? Note);

    public record CompensateToolLiabilityDto(decimal? Amount, string? Note);

    public record WriteOffToolLiabilityDto(string? Note);
}
