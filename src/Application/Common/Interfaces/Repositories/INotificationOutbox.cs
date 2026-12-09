using Domain.Models.Notifications;
using Domain.Models.Users;

namespace Application.Common.Interfaces.Repositories;

public interface INotificationOutbox
{
    /// <returns><c>false</c> — таке сповіщення вже є в черзі чи вже надсилалося.</returns>
    Task<bool> EnqueueAsync(UserId userId, string kind, string dedupKey, Guid? referenceId,
        string title, string body, string route, CancellationToken cancellationToken);

    Task<IReadOnlyList<NotificationOutboxItem>> DueAsync(DateTime now, int take, CancellationToken cancellationToken);

    /// <summary>Зберігає зміни відстежуваних записів.</summary>
    Task SaveAsync(CancellationToken cancellationToken);
}
