using Application.Common.Interfaces.Repositories;
using Domain.Models.Sync;
using Domain.Models.Users;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories
{
    public class SyncActionRepository(ApplicationDbContext context) : ISyncActionRepository
    {
        // IgnoreQueryFilters: той самий UUID не можна прийняти вдруге ні від кого.
        public Task<SyncAction?> FindAsync(Guid id, CancellationToken cancellationToken) =>
            context.SyncActions.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        public Task<SyncAction?> FindOwnAsync(Guid id, CancellationToken cancellationToken) =>
            context.SyncActions.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        public Task<int> CountWithFilesAsync(UserId userId, CancellationToken cancellationToken) =>
            context.SyncActions.CountAsync(a => a.UserId == userId && a.FileId != null && a.ResolvedAt == null, cancellationToken);

        public Task<int> CountReviewAsync(UserId userId, CancellationToken cancellationToken) =>
            context.SyncActions.CountAsync(
                a => a.UserId == userId && a.Status == SyncStatuses.Review, cancellationToken);

        public async Task AddAsync(SyncAction entity, CancellationToken cancellationToken)
        {
            await context.SyncActions.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        public Task UpdateAsync(SyncAction entity, CancellationToken cancellationToken) =>
            context.SaveChangesAsync(cancellationToken);
    }
}
