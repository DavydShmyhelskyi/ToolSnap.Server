using Domain.Models.Sync;

namespace Application.Common.Interfaces.Repositories;

public interface ISyncActionRepository
{
    /// <summary>Дія за ключем телефона, у будь-якій компанії.</summary>
    Task<SyncAction?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Для перегляду адміністратором: лише своя компанія, з відстеженням змін.</summary>
    Task<SyncAction?> FindOwnAsync(Guid id, CancellationToken cancellationToken);

    Task AddAsync(SyncAction entity, CancellationToken cancellationToken);
    Task UpdateAsync(SyncAction entity, CancellationToken cancellationToken);
}
