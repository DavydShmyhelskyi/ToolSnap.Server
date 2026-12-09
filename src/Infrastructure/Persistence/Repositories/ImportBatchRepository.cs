using Application.Common.Interfaces.Repositories;
using Domain.Models.Imports;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories
{
    public class ImportBatchRepository(ApplicationDbContext context) : IImportBatchRepository
    {
        // Компанію обмежує глобальний фільтр запитів (ITenantOwned).
        public Task<ImportBatch?> FindAsync(string type, string fileHash, CancellationToken cancellationToken) =>
            context.ImportBatches.AsNoTracking()
                .FirstOrDefaultAsync(b => b.Type == type && b.FileHash == fileHash, cancellationToken);

        public async Task AddAsync(ImportBatch batch, CancellationToken cancellationToken)
        {
            await context.ImportBatches.AddAsync(batch, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }
    }
}
