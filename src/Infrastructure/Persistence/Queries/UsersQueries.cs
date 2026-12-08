using Application.Common.Interfaces.Queries;
using Domain.Models.Roles;
using Domain.Models.Users;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class UsersQueries(ApplicationDbContext context) : IUsersQueries
    {
        public async Task<IReadOnlyList<User>> GetAllAsync(CancellationToken cancellationToken)
            => await context.Users
                .Include(u => u.Role)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

        public async Task<Option<User>> GetByIdAsync(UserId userId, CancellationToken cancellationToken)
        {
            var user = await context.Users
                .Include(u => u.Role)
                .Include(u => u.Photo)
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
            
            return user == null ? Option<User>.None : Option<User>.Some(user);
        }

        public async Task<IReadOnlyList<User>> GetAllByRoleAsync(RoleId roleId, CancellationToken cancellationToken)
            => await context.Users
                .Include(u => u.Role)
                .Where(u => u.RoleId == roleId)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

        public async Task<Option<User>> GetByNameAsync(string name, CancellationToken cancellationToken)
        {
            var user = await context.Users
                .Include(u => u.Role)
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.FullName.ToLower() == name.ToLower(), cancellationToken);
            
            return user == null ? Option<User>.None : Option<User>.Some(user);
        }

        // IgnoreQueryFilters: login runs BEFORE a tenant exists (the tenant is
        // resolved FROM the user found here). Email is globally unique, so the
        // lookup is unambiguous across companies.
        //
        // БЕЗ AsNoTracking: логін записує користувачеві refresh-токен, а на
        // від'єднаній сутності SaveChanges нічого не зберігав — сесія жила
        // лише до кінця дії access-токена. Відстеження також дає спільний
        // екземпляр Role із RolesQueries, тож конфлікту ключів не виникає.
        public async Task<Option<User>> GetByEmailAsync(string email, CancellationToken cancellationToken)
        {
            var user = await context.Users
                .IgnoreQueryFilters()
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower(), cancellationToken);

            return user == null ? Option<User>.None : Option<User>.Some(user);
        }

        // IgnoreQueryFilters: token refresh also runs before a tenant is known.
        public async Task<User?> GetForSessionAsync(UserId id, CancellationToken cancellationToken)
        {
            // Роль потрібна у відповіді; сам користувач під час оновлення не змінюється.
            return await context.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        }
    }
}
