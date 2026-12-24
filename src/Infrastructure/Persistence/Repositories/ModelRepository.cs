using Application.Common.Interfaces.Repositories;
using Domain.Models.Sync;
using Domain.Models.ToolInfo;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories
{
    public class ModelRepository(ApplicationDbContext context) : IModelRepository
    {
        public async Task<Model> AddAsync(Model entity, CancellationToken cancellationToken)
        {
            await context.Models.AddAsync(entity, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<Model> UpdateAsync(Model entity, CancellationToken cancellationToken)
        {
            context.Models.Update(entity);
            // Тип і бренд — частина картки інструмента на телефоні. Системна модель спільна, тому інструменти всіх компаній.
            foreach (var tool in await context.Tools.IgnoreQueryFilters().Where(t => t.ModelId == entity.Id)
                         .Select(t => new { t.Id, t.CompanyId }).ToListAsync(cancellationToken))
                context.SyncChanges.Add(SyncChange.New(tool.CompanyId, SyncSectionNames.Tools, tool.Id.Value));
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }

        public async Task<Model> DeleteAsync(Model entity, CancellationToken cancellationToken)
        {
            context.Models.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);
            return entity;
        }
    }
}