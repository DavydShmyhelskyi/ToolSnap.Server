using System.Data;

namespace Application.Common.Interfaces;

public interface IApplicationDbContext
{
    /// <summary>Усередині вже відкритої транзакції дає точку збереження.</summary>
    Task<IDbTransaction> BeginTransactionAsync(CancellationToken cancellationToken);

    /// <summary>Забуває відстежувані об'єкти після відкоту.</summary>
    void ClearTracked();
}