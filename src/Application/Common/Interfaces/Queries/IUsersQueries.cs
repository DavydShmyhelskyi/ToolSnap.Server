using Domain.Models.Roles;
using Domain.Models.Users;
using LanguageExt;

namespace Application.Common.Interfaces.Queries
{
    public interface IUsersQueries
    {
        Task<IReadOnlyList<User>> GetAllAsync(CancellationToken cancellationToken);
        Task<Option<User>> GetByIdAsync(UserId userId, CancellationToken cancellationToken);
        Task<IReadOnlyList<User>> GetAllByRoleAsync(RoleId roleId, CancellationToken cancellationToken);
        Task<Option<User>> GetByNameAsync(string name, CancellationToken cancellationToken);
        Task<Option<User>> GetByEmailAsync(string email, CancellationToken cancellationToken);
        /// <summary>За тим, що ввели в полі входу: email, телефон або ім'я користувача.</summary>
        Task<Option<User>> GetByLoginAsync(string login, CancellationToken cancellationToken);
        /// <summary>Що з перелічених уже належить іншому користувачу (будь-якої компанії).</summary>
        Task<LoginKind?> FindTakenLoginAsync(
            string? email, string? phone, string? username, UserId? except,
            CancellationToken cancellationToken);
        /// <summary>Власник сесії під час оновлення токена: компанія ще не відома.</summary>
        Task<User?> GetForSessionAsync(UserId id, CancellationToken cancellationToken);
    }
}
