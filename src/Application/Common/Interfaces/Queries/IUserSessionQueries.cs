using Domain.Models.Users;

namespace Application.Common.Interfaces.Queries
{
    public interface IUserSessionQueries
    {
        Task<IReadOnlyList<UserSession>> GetActiveByUserAsync(UserId userId, CancellationToken cancellationToken);

        /// <summary>
        /// <c>null</c> — сесії вже немає або її власника вимкнено; інакше — чи
        /// мусить він спершу змінити тимчасовий пароль.
        /// </summary>
        Task<bool?> GetPasswordChangeRequiredAsync(
            UserSessionId id, UserId userId, Guid? roleId, CancellationToken cancellationToken);
    }
}
