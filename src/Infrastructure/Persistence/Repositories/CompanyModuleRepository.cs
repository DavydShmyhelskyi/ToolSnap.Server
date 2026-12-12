using Application.Common.Interfaces.Repositories;
using Domain.Models.Modules;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories
{
    public class CompanyModuleRepository(ApplicationDbContext context) : ICompanyModuleRepository
    {
        // IgnoreQueryFilters: потрібні модулі саме названої компанії, зокрема фоновим службам.
        public async Task<IReadOnlyList<CompanyModule>> EnabledAsync(Guid companyId, CancellationToken cancellationToken) =>
            await context.CompanyModules.IgnoreQueryFilters().AsNoTracking()
                .Where(m => m.CompanyId == companyId)
                .OrderBy(m => m.Module)
                .ToListAsync(cancellationToken);

        public async Task EnableAsync(CompanyModule module, CancellationToken cancellationToken)
        {
            var exists = await context.CompanyModules.IgnoreQueryFilters()
                .AnyAsync(m => m.CompanyId == module.CompanyId && m.Module == module.Module, cancellationToken);
            if (exists) return;

            await context.CompanyModules.AddAsync(module, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        public async Task DisableAsync(Guid companyId, string module, CancellationToken cancellationToken)
        {
            var row = await context.CompanyModules.IgnoreQueryFilters()
                .FirstOrDefaultAsync(m => m.CompanyId == companyId && m.Module == module, cancellationToken);
            if (row is null) return;

            context.CompanyModules.Remove(row);
            await context.SaveChangesAsync(cancellationToken);
        }
    }
}
