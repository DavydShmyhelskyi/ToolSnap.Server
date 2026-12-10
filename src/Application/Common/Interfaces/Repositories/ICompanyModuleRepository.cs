using Domain.Models.Modules;

namespace Application.Common.Interfaces.Repositories;

public interface ICompanyModuleRepository
{
    /// <summary>Увімкнені модулі названої компанії (і поза запитом компанії).</summary>
    Task<IReadOnlyList<CompanyModule>> EnabledAsync(Guid companyId, CancellationToken cancellationToken);

    Task EnableAsync(CompanyModule module, CancellationToken cancellationToken);
    Task DisableAsync(Guid companyId, string module, CancellationToken cancellationToken);
}
