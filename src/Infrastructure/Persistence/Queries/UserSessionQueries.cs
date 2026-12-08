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

        public Task<bool> IsActiveAsync(UserSessionId id, UserId userId, CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            // IgnoreQueryFilters: перевірка токена йде ще до того, як відома компанія.
            return context.UserSessions.AnyAsync(s =>
                    s.Id == id && s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now
                    && context.Users.IgnoreQueryFilters().Any(u => u.Id == userId && u.IsActive),
                cancellationToken);
        }
    }
}
