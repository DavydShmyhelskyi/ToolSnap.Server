using System.Linq.Expressions;

namespace Application.Common.Interfaces
{
    public enum DictionaryRefusal
    {
        /// <summary>Системний запис змінює лише розробник застосунку.</summary>
        SystemEntry,
        /// <summary>На запис спирається код — його не змінює ніхто.</summary>
        Protected,
        /// <summary>Така назва вже є серед видимих записів.</summary>
        Duplicate
    }

    public interface IDictionaryAccess
    {
        /// <summary>
        /// Чи можна змінити або видалити запис. <c>null</c> — можна (зокрема
        /// коли запису не видно: тоді команда відповість «не знайдено»).
        /// </summary>
        Task<DictionaryRefusal?> CheckEditAsync<TEntry>(
            Expression<Func<TEntry, bool>> entry,
            Expression<Func<TEntry, bool>>? duplicate,
            CancellationToken cancellationToken)
            where TEntry : class;
    }
}
