using Domain.Models.Users;

namespace Application.Common.Interfaces.Repositories
{
    public interface IUserSessionRepository
    {
        Task<UserSession> AddAsync(UserSession entity, CancellationToken cancellationToken);

        /// <summary>Відстежувана сесія за хешем поточного чи попереднього токена.</summary>
        Task<UserSession?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);

        Task<UserSession?> FindAsync(UserSessionId id, UserId userId, CancellationToken cancellationToken);

        /// <summary>Закрити всі сесії користувача, крім <paramref name="except"/>.</summary>
        Task RevokeAllAsync(UserId userId, UserSessionId? except, CancellationToken cancellationToken);

        /// <returns><c>false</c> — сесію тим часом змінив інший запит.</returns>
        Task<bool> TrySaveAsync(CancellationToken cancellationToken);
    }
}
