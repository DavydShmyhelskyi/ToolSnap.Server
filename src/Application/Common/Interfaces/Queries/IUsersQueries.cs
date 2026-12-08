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
        /// <summary>Власник сесії під час оновлення токена: компанія ще не відома.</summary>
        Task<User?> GetForSessionAsync(UserId id, CancellationToken cancellationToken);
    }
}
