using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Domain.Models.Roles;
using Domain.Models.Users;

namespace Application.Entities.Users
{
    public static class UserAccessRules
    {
        public static bool IsSelf(this ICurrentUser actor, User target) => actor.Id == target.Id;

        /// <summary>
        /// Власник компанії керує адміністраторами й працівниками, адміністратор — лише
        /// працівниками. Власника компанії не може змінити ніхто, крім нього самого.
        /// </summary>
        public static async Task<bool> CanManageAsync(
            this ICurrentUser actor,
            User target,
            IRolesQueries roles,
            CancellationToken cancellationToken)
        {
            var role = await roles.GetByIdAsync(target.RoleId, cancellationToken);
            return role.Match(r => RoleNames.CanAssign(actor.Role, r.Title), () => false);
        }
    }
}
