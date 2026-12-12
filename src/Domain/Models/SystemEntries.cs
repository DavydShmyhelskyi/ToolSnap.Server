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

        public static readonly IReadOnlyList<string> ToolStatuses =
            ["доступний", "використовується", "на обслуговуванні", "втрачений"];

        /// <summary>Статуси, з якими інструмент не видають, не передають і не здають в оренду.</summary>
        public static readonly IReadOnlyList<string> BlockedToolStatuses =
            ["на обслуговуванні", "втрачений"];

        public static readonly IReadOnlyList<string> VehicleStatuses =
            ["в роботі", "на то", "в ремонті", "простій", "списана"];
    }
}
