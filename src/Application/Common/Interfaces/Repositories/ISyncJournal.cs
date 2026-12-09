namespace Application.Common.Interfaces.Repositories;

public interface ISyncJournal
{
    /// <summary>
    /// Видаляє записи журналу, зроблені до <paramref name="before"/>, і зсуває межу
    /// очищення, щоб старі телефони отримали повну синхронізацію.
    /// </summary>
    /// <returns>Скільки записів видалено.</returns>
    Task<int> PurgeAsync(DateTime before, CancellationToken cancellationToken);
}
