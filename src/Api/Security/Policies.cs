using Domain.Models.Roles;
using Microsoft.AspNetCore.Authorization;

namespace Api.Security
{
    /// <summary>Усі правила доступу за ролями в одному місці.</summary>
    public static class Policies
    {
        /// <summary>Керування компанією: власник компанії або адміністратор.</summary>
        public const string CompanyAdmin = nameof(CompanyAdmin);

        /// <summary>Лише власник компанії (оплата підписки).</summary>
        public const string CompanyOwner = nameof(CompanyOwner);

        /// <summary>
        /// Довідники, у яких є і системні, і власні записи компаній. Чий саме
        /// запис можна змінити, перевіряється під час збереження.
        /// </summary>
        public const string DictionaryEditor = nameof(DictionaryEditor);

        /// <summary>Спільні системні довідники.</summary>
        public const string AppDeveloper = nameof(AppDeveloper);

        public static void AddToolSnapPolicies(this AuthorizationOptions options)
        {
            options.AddPolicy(CompanyAdmin, policy =>
                policy.RequireRole(RoleNames.Owner, RoleNames.Admin));
            options.AddPolicy(CompanyOwner, policy =>
                policy.RequireRole(RoleNames.Owner));
            options.AddPolicy(DictionaryEditor, policy =>
                policy.RequireRole(RoleNames.Owner, RoleNames.Admin, RoleNames.AppDeveloper));
            options.AddPolicy(AppDeveloper, policy =>
                policy.RequireRole(RoleNames.AppDeveloper));
        }
    }
}
