using Application.Common.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories
{
    public class SyncJournal(ApplicationDbContext context) : ISyncJournal
    {
        public async Task<int> PurgeAsync(DateTime before, CancellationToken cancellationToken)
        {
            var newest = await context.SyncChanges
                .Where(c => c.ChangedAt < before)
                .MaxAsync(c => (long?)c.TransactionId, cancellationToken);
            if (newest is null) return 0;

            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            // Межа зсувається разом із видаленням: телефон не має побачити «порожній» журнал
            // за позначкою, до якої записи вже зникли.
            var horizon = await context.SyncHorizons.SingleAsync(cancellationToken);
            horizon.Advance(newest.Value);
            await context.SaveChangesAsync(cancellationToken);
            var deleted = await context.SyncChanges
                .Where(c => c.TransactionId <= newest.Value)
                .ExecuteDeleteAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return deleted;
        }
    }
}
