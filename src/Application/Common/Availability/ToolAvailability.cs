using Application.Common.Interfaces.Queries;
using Domain.Models;
using Domain.Models.ToolInfo;
using Domain.Models.Tools;

namespace Application.Common.Availability;

public static class ToolAvailability
{
    /// <summary>
    /// Втрачений, списаний інструмент і інструмент на обслуговуванні не можна взяти, передати
    /// чи здати в оренду. Статус розпізнається за системною назвою.
    /// </summary>
    public static async Task<bool> IsBlockedAsync(
        this IToolStatusQueries statuses, Tool tool, CancellationToken cancellationToken)
    {
        var status = await statuses.GetByIdAsync(tool.ToolStatusId, cancellationToken);
        return status.Exists(s => SystemEntries.BlockedToolStatuses.Contains(s.Title));
    }

    /// <summary>
    /// Статус для збереження. «Використовується» руками не ставлять: «видано» рахується з видач,
    /// тому старі клієнти й шаблони імпорту з ним отримують «доступний».
    /// </summary>
    public static async Task<ToolStatusId> StoredIdAsync(
        this IToolStatusQueries statuses, ToolStatus status, CancellationToken cancellationToken) =>
        status.Title != SystemEntries.ToolInUse
            ? status.Id
            : (await statuses.GetByTitleAsync(SystemEntries.ToolAvailable, cancellationToken))
                .Match(available => available.Id, () => status.Id);
}
