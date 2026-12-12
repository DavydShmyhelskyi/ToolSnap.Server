using Domain.Models.Notifications;
using Domain.Models.Users;

namespace Application.Common.Interfaces.Repositories;

public interface INotificationOutbox
{
    /// <summary>
    /// Ставить сповіщення в чергу. Зберігає <b>одним</b> <c>SaveChanges</c> разом з іншими
    /// зміненими об'єктами того самого контексту — так позначка в даних (наприклад,
    /// «нагадування надіслано») і запис у черзі потрапляють у базу в одній транзакції.
    /// </summary>
    /// <returns><c>false</c> — таке сповіщення вже є в черзі чи вже надсилалося.</returns>
    Task<bool> EnqueueAsync(UserId userId, string kind, string dedupKey, Guid? referenceId,
        string title, string body, string route, CancellationToken cancellationToken);

    /// <summary>
    /// Те саме, що <see cref="EnqueueAsync"/>, але надсилати не раніше за <paramref name="notBefore"/>.
    /// </summary>
    Task<bool> EnqueueNotBeforeAsync(UserId userId, string kind, string dedupKey, Guid? referenceId,
        string title, string body, string route, DateTime notBefore, CancellationToken cancellationToken);

    Task<IReadOnlyList<NotificationOutboxItem>> DueAsync(DateTime now, int take, CancellationToken cancellationToken);

    /// <summary>
    /// Захоплює до <paramref name="take"/> сповіщень, яким настав час: одним коротким оновленням
    /// з <c>FOR UPDATE SKIP LOCKED</c> переносить їхній <c>next_attempt_at</c> на
    /// <paramref name="now"/> + <paramref name="lease"/> (оренда). Інший екземпляр сервісу ці
    /// записи вже не візьме; якщо процес упаде, після оренди їх знову можна взяти.
    /// </summary>
    Task<IReadOnlyList<NotificationOutboxItem>> ClaimDueAsync(DateTime now, int take, TimeSpan lease,
        CancellationToken cancellationToken);

    /// <summary>Зберігає зміни відстежуваних записів.</summary>
    Task SaveAsync(CancellationToken cancellationToken);
}
