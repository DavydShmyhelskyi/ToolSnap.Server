using Domain.Models.Users;

namespace Application.Common.Interfaces.Repositories
{
    public interface IUserDevicesRepository
    {
        /// <summary>
        /// Запам'ятовує пристрій сесії. Той самий ідентифікатор не може належати двом
        /// пристроям (телефон перейшов до іншого користувача): старий запис зникає.
        /// </summary>
        Task RegisterAsync(UserId userId, UserSessionId? sessionId, string fcmToken, CancellationToken cancellationToken);

        /// <summary>Забути пристрій сесії (вихід, вимкнений push).</summary>
        Task RemoveForSessionAsync(UserSessionId sessionId, CancellationToken cancellationToken);

        /// <summary>Забути пристрої всіх сесій користувача, крім <paramref name="except"/>.</summary>
        Task RemoveForUserAsync(UserId userId, UserSessionId? except, CancellationToken cancellationToken);

        /// <summary>
        /// Пристрої, куди слати: сесія діє, не вимкнена й підтверджувалась не раніше,
        /// ніж <paramref name="staleAfter"/> тому.
        /// </summary>
        Task<IReadOnlyList<UserDevice>> ActiveAsync(
            UserId userId, DateTime now, TimeSpan staleAfter, CancellationToken cancellationToken);

        /// <summary>Видаляє пристрої без такої сесії.</summary>
        /// <returns>Скільки записів видалено.</returns>
        Task<int> RemoveInactiveAsync(DateTime now, TimeSpan staleAfter, CancellationToken cancellationToken);

        Task RemoveAsync(Guid deviceId, CancellationToken cancellationToken);
    }
}
