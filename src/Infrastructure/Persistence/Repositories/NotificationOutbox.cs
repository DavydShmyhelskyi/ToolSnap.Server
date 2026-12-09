using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Domain.Models.Notifications;
using Domain.Models.Users;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories
{
    public class NotificationOutbox(ApplicationDbContext context) : INotificationOutbox
    {
        public async Task<bool> EnqueueAsync(UserId userId, string kind, string dedupKey, Guid? referenceId,
            string title, string body, string route, CancellationToken cancellationToken)
        {
            if (await context.NotificationOutbox.AnyAsync(x => x.DedupKey == dedupKey, cancellationToken))
                return false;

            var item = NotificationOutboxItem.New(userId, kind, dedupKey, referenceId, title, body, route);
            try
            {
                await context.NotificationOutbox.AddAsync(item, cancellationToken);
                await context.SaveChangesAsync(cancellationToken);
                return true;
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                // Паралельний запит встиг раніше.
                context.Entry(item).State = EntityState.Detached;
                return false;
            }
        }

        public async Task<IReadOnlyList<NotificationOutboxItem>> DueAsync(
            DateTime now, int take, CancellationToken cancellationToken)
            => await context.NotificationOutbox
                .Where(x => x.Status == OutboxStatuses.Pending && x.NextAttemptAt <= now)
                .OrderBy(x => x.NextAttemptAt)
                .Take(take)
                .ToListAsync(cancellationToken);

        public Task SaveAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
    }
}
