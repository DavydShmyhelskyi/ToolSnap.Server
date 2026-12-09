using Domain.Models.Imports;

namespace Application.Common.Interfaces.Repositories;

public interface IImportBatchRepository
{
    /// <summary>Імпорт цієї компанії з таким самим типом і хешем файлу, якщо він уже був.</summary>
    Task<ImportBatch?> FindAsync(string type, string fileHash, CancellationToken cancellationToken);

    Task AddAsync(ImportBatch batch, CancellationToken cancellationToken);
}
