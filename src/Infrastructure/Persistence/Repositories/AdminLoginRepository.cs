using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Domain.Models.Users;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories
{
    public class AdminLoginRepository(ApplicationDbContext context) : IAdminLoginRepository
    {
        public async Task<bool> AddAsync(AdminLoginRequest request, CancellationToken cancellationToken)
        {
            try
            {
                await context.AdminLoginRequests.AddAsync(request, cancellationToken);
                await context.SaveChangesAsync(cancellationToken);
                return true;
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                context.Entry(request).State = EntityState.Detached;
                return false;
            }
        }

        public Task<AdminLoginRequest?> FindPendingByCodeAsync(
            string codeHash, DateTime now, CancellationToken cancellationToken) =>
            context.AdminLoginRequests.FirstOrDefaultAsync(
                x => x.CodeHash == codeHash && x.Status == AdminLoginStatuses.Pending && x.ExpiresAt > now,
                cancellationToken);

        public Task<AdminLoginRequest?> FindAsync(Guid id, CancellationToken cancellationToken) =>
            context.AdminLoginRequests.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        public async Task<bool> TryConsumeAsync(Guid id, CancellationToken cancellationToken) =>
            await context.AdminLoginRequests.Where(x => x.Id == id && x.Status == AdminLoginStatuses.Approved)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, AdminLoginStatuses.Consumed), cancellationToken) > 0;

        public Task SaveAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

        public async Task PurgeOldAsync(DateTime before, CancellationToken cancellationToken) =>
            await context.AdminLoginRequests.Where(x => x.ExpiresAt < before).ExecuteDeleteAsync(cancellationToken);
    }
}
