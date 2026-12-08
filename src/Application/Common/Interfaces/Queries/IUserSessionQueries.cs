using Domain.Models.Users;

namespace Application.Common.Interfaces.Queries
{
    public interface IUserSessionQueries
    {
        Task<IReadOnlyList<UserSession>> GetActiveByUserAsync(UserId userId, CancellationToken cancellationToken);

        /// <summary>Чи жива сесія і чи не вимкнений її власник.</summary>
        Task<bool> IsActiveAsync(UserSessionId id, UserId userId, CancellationToken cancellationToken);
    }
}
