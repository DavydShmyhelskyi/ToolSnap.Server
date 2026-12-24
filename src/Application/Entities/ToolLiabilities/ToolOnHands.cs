using Application.Common.Interfaces.Queries;
using Domain.Models.ToolLiabilities;

namespace Application.Entities.ToolLiabilities;

/// <summary>
/// Поки інструмент у людини на руках, вона має рівно один відкритий запис відповідальності. Без нього «загублено» не було б
/// куди записати, а другий такий самий база не прийме.
/// </summary>
internal static class ToolOnHands
{
    /// <summary>Борг закривається чи прибирається, а людина й далі тримає інструмент, і відкритого запису не лишиться.</summary>
    public static async Task<bool> NeedsOpenRecordAsync(
        IToolLiabilityQueries queries, ToolLiability debt, CancellationToken cancellationToken)
    {
        if (debt.ToolAssignment is not { ReturnedAt: null, CancelledAt: null } assignment || assignment.UserId != debt.UserId)
            return false;
        var current = await queries.GetOpenByToolAssignmentIdAsync(debt.ToolAssignmentId, cancellationToken);
        return !current.Exists(l => l.Status == ToolLiabilityStatus.Open);
    }

    /// <summary>Розрахунок за пошкодження не звільняє від самого інструмента; за втраченим уже нічого не числиться.</summary>
    public static async Task<bool> StaysAfterSettlingAsync(
        IToolLiabilityQueries queries, ToolLiability debt, CancellationToken cancellationToken) =>
        debt.Status is ToolLiabilityStatus.Damaged or ToolLiabilityStatus.DamageReported
        && await NeedsOpenRecordAsync(queries, debt, cancellationToken);
}
