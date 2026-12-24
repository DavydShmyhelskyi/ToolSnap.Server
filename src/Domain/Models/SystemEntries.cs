namespace Domain.Models
{
    /// <summary>
    /// Системні записи, на назви яких спирається код сервера чи застосунків.
    /// Їх не можна перейменувати чи видалити.
    /// </summary>
    public static class SystemEntries
    {
        public const string GenericBrand = "generic";
        public const string Warehouse = "склад";

        public static readonly IReadOnlyList<string> ActionTypes = ["take", "return"];
        public static readonly IReadOnlyList<string> PhotoTypes = ["front", "back"];

        /// <summary>Без позначки: вільний інструмент чи виданий, показують видачі.</summary>
        public const string ToolAvailable = "доступний";

        /// <summary>
        /// Застарілий: «видано» рахується з видач, тож руками його не ставлять. Запис лишається
        /// в довіднику для старих даних і читається так само, як <see cref="ToolAvailable"/>.
        /// </summary>
        public const string ToolInUse = "використовується";

        /// <summary>
        /// Позначки, які ставить адміністратор. З ними інструмент не видають, не передають і не
        /// здають в оренду. Оголошено до <see cref="ToolStatuses"/>, бо той їх містить.
        /// </summary>
        public static readonly IReadOnlyList<string> BlockedToolStatuses =
            ["на обслуговуванні", "втрачений", "списаний"];

        /// <summary>Код позначки для телефона, який не знає назв статусів; <c>null</c> — позначки немає.</summary>
        public static string? ToolMarkCode(string? status) => status switch
        {
            "на обслуговуванні" => "service",
            "втрачений" => "lost",
            "списаний" => "written_off",
            _ => null
        };

        public static readonly IReadOnlyList<string> ToolStatuses =
            [ToolAvailable, ToolInUse, .. BlockedToolStatuses];

        public static readonly IReadOnlyList<string> VehicleStatuses =
            ["в роботі", "на то", "в ремонті", "простій", "списана"];

        public const string VehicleInService = "service";
        public const string VehicleInRepair = "repair";
        public const string VehicleWrittenOff = "written_off";

        /// <summary>
        /// Код позначки техніки. Списану не бере ніхто; у ремонті чи на ТО беруть після попередження.
        /// </summary>
        public static string? VehicleMarkCode(string? status) => status switch
        {
            "на то" => VehicleInService,
            "в ремонті" => VehicleInRepair,
            "списана" => VehicleWrittenOff,
            _ => null
        };
    }
}
