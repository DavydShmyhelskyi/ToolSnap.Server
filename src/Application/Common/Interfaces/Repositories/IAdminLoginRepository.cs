using Domain.Models.Users;

namespace Application.Common.Interfaces.Repositories;

public interface IAdminLoginRepository
{
    Task<bool> AddAsync(AdminLoginRequest request, CancellationToken cancellationToken);

    /// <summary>Невикористаний код, строк якого ще не минув.</summary>
    Task<AdminLoginRequest?> FindPendingByCodeAsync(string codeHash, DateTime now, CancellationToken cancellationToken);

    Task<AdminLoginRequest?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task SaveAsync(CancellationToken cancellationToken);

    /// <summary>Прибирає запити, що давно втратили сенс.</summary>
    Task PurgeOldAsync(DateTime before, CancellationToken cancellationToken);
}
