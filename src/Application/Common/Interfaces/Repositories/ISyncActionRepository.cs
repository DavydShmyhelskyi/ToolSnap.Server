using Domain.Models.Sync;
using Domain.Models.Users;

namespace Application.Common.Interfaces.Repositories;

public interface ISyncActionRepository
{
    /// <summary>Дія за ключем телефона, у будь-якій компанії.</summary>
    Task<SyncAction?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Для перегляду адміністратором: лише своя компанія, з відстеженням змін.</summary>
    Task<SyncAction?> FindOwnAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Скільки ще не розглянутих дій працівника лежить разом із фото.</summary>
    Task<int> CountWithFilesAsync(UserId userId, CancellationToken cancellationToken);

    /// <summary>Скільки дій працівника вже чекає на перегляд.</summary>
    Task<int> CountReviewAsync(UserId userId, CancellationToken cancellationToken);

    Task AddAsync(SyncAction entity, CancellationToken cancellationToken);
    Task UpdateAsync(SyncAction entity, CancellationToken cancellationToken);
}
