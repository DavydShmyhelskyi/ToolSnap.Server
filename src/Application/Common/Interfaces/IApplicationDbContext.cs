using System.Data;

namespace Application.Common.Interfaces;

public interface IApplicationDbContext
{
    /// <summary>Усередині вже відкритої транзакції дає точку збереження.</summary>
    Task<IDbTransaction> BeginTransactionAsync(CancellationToken cancellationToken);

    /// <summary>Чи відкрито вже транзакцію: команда виконується всередині іншої.</summary>
    bool InTransaction { get; }

    /// <summary>Черга за назвою до кінця поточної транзакції.</summary>
    Task LockAsync(string name, CancellationToken cancellationToken);

    /// <summary>Забуває відстежувані об'єкти після відкоту.</summary>
    void ClearTracked();
}