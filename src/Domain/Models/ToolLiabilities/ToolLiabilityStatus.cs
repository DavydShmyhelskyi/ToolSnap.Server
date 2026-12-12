namespace Domain.Models.ToolLiabilities
{
    /// <summary>
    /// Життєвий цикл матеріальної відповідальності.
    /// Відкриті стани (ClosedAt IS NULL): Open, Damaged, Lost —
    /// саме вони формують суму, яка "висить" на працівнику.
    /// Закриті: Returned, Transferred, Compensated, WrittenOff.
    /// </summary>
    public enum ToolLiabilityStatus
    {
        /// <summary>Інструмент на руках — відповідальність діє.</summary>
        Open = 0,

        /// <summary>Повернуто справним — відповідальність знято.</summary>
        Returned = 1,

        /// <summary>Передано іншому працівнику — закрито, борг перейшов на нове зобовʼязання.</summary>
        Transferred = 2,

        /// <summary>Повернуто пошкодженим — борг лишається відкритим.</summary>
        Damaged = 3,

        /// <summary>Не повернуто / загублено — борг лишається відкритим.</summary>
        Lost = 4,

        /// <summary>Працівник відшкодував — закрито.</summary>
        Compensated = 5,

        /// <summary>Компанія списала збиток — закрито.</summary>
        WrittenOff = 6,

        /// <summary>
        /// Працівник повернув пошкодженим, адміністратор ще не підтвердив.
        /// Запис відкритий, але боргом не є: суми немає.
        /// </summary>
        DamageReported = 7,

        /// <summary>Видачу скасовано — закрито без суми.</summary>
        Cancelled = 8
    }
}
