using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;

namespace Infrastructure.Services
{
    public class ModuleAccess(ICompanyModuleRepository modules) : IModuleAccess
    {
        private readonly Dictionary<Guid, IReadOnlyList<string>> _cache = [];

        public async Task<IReadOnlyList<string>> EnabledAsync(Guid companyId, CancellationToken cancellationToken)
        {
            if (_cache.TryGetValue(companyId, out var cached))
                return cached;

            var enabled = (await modules.EnabledAsync(companyId, cancellationToken)).Select(m => m.Module).ToList();
            return _cache[companyId] = enabled;
        }

        public async Task<bool> IsEnabledAsync(Guid companyId, string module, CancellationToken cancellationToken) =>
            (await EnabledAsync(companyId, cancellationToken)).Contains(module);
    }
}
