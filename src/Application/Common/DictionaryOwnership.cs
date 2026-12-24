using Application.Common.Interfaces;
using Domain.Models.Roles;

namespace Application.Common
{
    public static class DictionaryOwnership
    {
        /// <summary>
        /// Чий новий запис довідника: розробник застосунку додає системні
        /// (<c>null</c>), власник компанії і адміністратор — власні записи компанії.
        /// </summary>
        public static Guid? DictionaryOwner(this ICurrentUser user, ICurrentTenant tenant) =>
            user.Role == RoleNames.AppDeveloper ? null : tenant.CompanyId;
    }
}
