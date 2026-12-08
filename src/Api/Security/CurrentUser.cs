using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Domain.Models.Roles;

namespace Api.Security
{
    /// <summary>
    /// Хто робить запит. Дані беруться лише з JWT — ніколи з тіла чи адреси
    /// запиту, тож клієнт не може видати себе за іншого користувача.
    /// </summary>
    public static class CurrentUser
    {
        /// <summary>Ролі, яким дозволено бачити й змінювати дані всієї компанії.</summary>
        private static readonly string[] PrivilegedRoles = [RoleNames.Admin, RoleNames.Owner];

        /// <summary>Ідентифікатор користувача з токена або <c>null</c>, якщо його немає.</summary>
        public static Guid? GetUserId(this ClaimsPrincipal user) =>
            Guid.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;

        /// <summary>Номер сесії пристрою з токена.</summary>
        public static Guid? GetSessionId(this ClaimsPrincipal user) =>
            Guid.TryParse(
                (user.FindFirst(ClaimTypes.Sid) ?? user.FindFirst(JwtRegisteredClaimNames.Sid))?.Value,
                out var id)
                ? id
                : null;

        /// <summary>
        /// Адміністратор або власник: бачить записи всіх працівників компанії.
        /// Звичайний працівник — лише власні.
        /// </summary>
        public static bool IsPrivileged(this ClaimsPrincipal user) =>
            PrivilegedRoles.Any(user.IsInRole);

        /// <summary>Чи може користувач працювати з даними працівника <paramref name="userId"/>.</summary>
        public static bool CanActFor(this ClaimsPrincipal user, Guid userId) =>
            user.IsPrivileged() || user.GetUserId() == userId;
    }
}
