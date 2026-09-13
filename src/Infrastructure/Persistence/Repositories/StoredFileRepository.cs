using Application.Common.Interfaces.Repositories;
using Domain.Models.Files;

namespace Infrastructure.Persistence.Repositories
{
    public class StoredFileRepository(ApplicationDbContext context) : IStoredFileRepository
    {
        public async Task<StoredFile> AddAsync(StoredFile entity, CancellationToken cancellationToken)
        {
            await context.Files.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<StoredFile> DeleteAsync(StoredFile entity, CancellationToken cancellationToken)
        {
            context.Files.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }
    }
}
