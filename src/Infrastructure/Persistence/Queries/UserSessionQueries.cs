using Application.Common.Interfaces.Queries;
using Domain.Models.Users;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class UserSessionQueries(ApplicationDbContext context) : IUserSessionQueries
    {
        public async Task<IReadOnlyList<UserSession>> GetActiveByUserAsync(
            UserId userId, CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            return await context.UserSessions
                .AsNoTracking()
                .Where(s => s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now)
                .OrderByDescending(s => s.LastUsedAt)
                .ToListAsync(cancellationToken);
        }

        public Task<bool?> GetPasswordChangeRequiredAsync(
            UserSessionId id, UserId userId, CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            // IgnoreQueryFilters: перевірка токена йде ще до того, як відома компанія.
            return context.UserSessions
                .Where(s => s.Id == id && s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now)
                .Join(context.Users.IgnoreQueryFilters().Where(u => u.Id == userId && u.IsActive),
                    s => s.UserId, u => u.Id, (s, u) => (bool?)u.MustChangePassword)
                .FirstOrDefaultAsync(cancellationToken);
        }
    }
}
