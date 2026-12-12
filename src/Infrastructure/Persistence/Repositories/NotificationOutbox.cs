using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Domain.Models.Notifications;
using Domain.Models.Users;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories
{
    public class NotificationOutbox(ApplicationDbContext context) : INotificationOutbox
    {
        public Task<bool> EnqueueAsync(UserId userId, string kind, string dedupKey, Guid? referenceId,
            string title, string body, string route, CancellationToken cancellationToken)
            => AddAsync(NotificationOutboxItem.New(userId, kind, dedupKey, referenceId, title, body, route),
                cancellationToken);

        public Task<bool> EnqueueNotBeforeAsync(UserId userId, string kind, string dedupKey, Guid? referenceId,
            string title, string body, string route, DateTime notBefore, CancellationToken cancellationToken)
            => AddAsync(NotificationOutboxItem.NewNotBefore(userId, kind, dedupKey, referenceId, title, body, route,
                notBefore), cancellationToken);

        private async Task<bool> AddAsync(NotificationOutboxItem item, CancellationToken cancellationToken)
        {
            if (await context.NotificationOutbox.AnyAsync(x => x.DedupKey == item.DedupKey, cancellationToken))
                return false;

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

        public async Task<IReadOnlyList<NotificationOutboxItem>> ClaimDueAsync(
            DateTime now, int take, TimeSpan lease, CancellationToken cancellationToken)
        {
            // Виняток із правила «лише EF»: SKIP LOCKED і UPDATE ... RETURNING у LINQ не
            // виразити (план docs/services.md, рішення 5). Усі значення — параметри.
            var leaseUntil = now + lease;
            var items = await context.NotificationOutbox
                .FromSql($"""
                    UPDATE notification_outbox SET next_attempt_at = {leaseUntil}
                    WHERE id IN (
                        SELECT id FROM notification_outbox
                        WHERE status = {OutboxStatuses.Pending} AND next_attempt_at <= {now}
                        ORDER BY next_attempt_at
                        FOR UPDATE SKIP LOCKED
                        LIMIT {take})
                    RETURNING *
                    """)
                .IgnoreQueryFilters()
                .AsTracking()
                .ToListAsync(cancellationToken);
            return items.OrderBy(x => x.CreatedAt).ToList();
        }

        public Task SaveAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
    }
}
