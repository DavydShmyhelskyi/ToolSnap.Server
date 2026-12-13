using Application.Common.Interfaces.Repositories;
using Domain.Models.Users;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories
{
    public class UserSessionRepository(ApplicationDbContext context) : IUserSessionRepository
    {
        public async Task<UserSession> AddAsync(UserSession entity, CancellationToken cancellationToken)
        {
            await context.UserSessions.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public Task<UserSession?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) =>
            context.UserSessions.FirstOrDefaultAsync(
                s => s.TokenHash == tokenHash || s.PreviousTokenHash == tokenHash, cancellationToken);

        public Task<UserSession?> FindAsync(
            UserSessionId id, UserId userId, CancellationToken cancellationToken) =>
            context.UserSessions.FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, cancellationToken);

        public async Task RevokeAllAsync(
            UserId userId, UserSessionId? except, CancellationToken cancellationToken)
        {
            var sessions = context.UserSessions.Where(s => s.UserId == userId && s.RevokedAt == null);
            if (except is not null)
                sessions = sessions.Where(s => s.Id != except);

            // Одним запитом повз трекер: у ньому вже лежить щойно змінений
            // користувач із роллю, і SaveChanges спробував би зберегти й її.
            var now = DateTime.UtcNow;
            await sessions.ExecuteUpdateAsync(
                s => s.SetProperty(x => x.RevokedAt, now), cancellationToken);
            // Пристрої закритих сесій push більше не отримують.
            var devices = context.UserDevices.Where(d => d.UserId == userId);
            if (except is not null)
                devices = devices.Where(d => d.SessionId != except);
            await devices.ExecuteDeleteAsync(cancellationToken);
        }

        public async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
        {
            try
            {
                await context.SaveChangesAsync(cancellationToken);
                return true;
            }
            catch (DbUpdateConcurrencyException ex)
            {
                foreach (var entry in ex.Entries)
                    entry.State = EntityState.Detached;
                return false;
            }
        }
    }
}
