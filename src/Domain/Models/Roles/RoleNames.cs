namespace Domain.Models.Roles
{
    /// <summary>Системні ролі, на які спирається код. Їх не можна перейменувати чи видалити.</summary>
    public static class RoleNames
    {
        /// <summary>Власник компанії: той, хто зареєстрував компанію.</summary>
        public const string Owner = "owner";
        public const string Admin = "admin";
        public const string Worker = "worker";

        /// <summary>
        /// Розробник застосунку: веде спільні системні довідники. Призначається
        /// лише конфігурацією сервера і не дає доступу до даних компаній.
        /// </summary>
        public const string AppDeveloper = "appdeveloper";

        public static readonly IReadOnlyList<string> System = [Owner, Admin, Worker, AppDeveloper];

        /// <summary>Чи може користувач з роллю <paramref name="actor"/> призначити роль <paramref name="role"/>.</summary>
        public static bool CanAssign(string? actor, string role) => actor switch
        {
            Owner => role is Admin or Worker,
            Admin => role is Worker,
            _ => false
        };
    }
}
