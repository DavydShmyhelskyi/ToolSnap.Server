using Domain.Models.Files;

namespace Application.Common.Interfaces.Repositories
{
    public interface IStoredFileRepository
    {
        Task<StoredFile> AddAsync(StoredFile entity, CancellationToken cancellationToken);
        Task<StoredFile> DeleteAsync(StoredFile entity, CancellationToken cancellationToken);
    }
}
