using Application.Common.Interfaces.Queries;
using Domain.Models;
using Domain.Models.Tools;

namespace Application.Common.Availability;

public static class ToolAvailability
{
    /// <summary>
    /// Втрачений інструмент і інструмент на обслуговуванні не можна взяти, передати
    /// чи здати в оренду. Статус розпізнається за системною назвою.
    /// </summary>
    public static async Task<bool> IsBlockedAsync(
        this IToolStatusQueries statuses, Tool tool, CancellationToken cancellationToken)
    {
        var status = await statuses.GetByIdAsync(tool.ToolStatusId, cancellationToken);
        return status.Exists(s => SystemEntries.BlockedToolStatuses.Contains(s.Title));
    }
}
