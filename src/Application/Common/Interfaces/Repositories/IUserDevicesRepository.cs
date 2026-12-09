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

        /// <summary>Пристрої, куди слати: сесія діє й не вимкнена.</summary>
        Task<IReadOnlyList<UserDevice>> ActiveAsync(UserId userId, DateTime now, CancellationToken cancellationToken);

        Task RemoveAsync(Guid deviceId, CancellationToken cancellationToken);
    }
}
