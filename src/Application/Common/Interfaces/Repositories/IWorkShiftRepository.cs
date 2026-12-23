using Domain.Models.Users;
using Domain.Models.WorkTime;

namespace Application.Common.Interfaces.Repositories;

/// <summary>Зміни для запису: повертає відстежувані об'єкти разом із перервами.</summary>
public interface IWorkShiftRepository
{
    Task<WorkShift?> GetOpenAsync(UserId userId, CancellationToken cancellationToken);
    Task<WorkShift?> GetAsync(Guid id, CancellationToken cancellationToken);
    /// <summary>Чи перетинається проміжок з іншою зміною працівника (<c>null</c> — без кінця).</summary>
    Task<bool> OverlapsAsync(UserId userId, DateTime start, DateTime? end, Guid? except,
        CancellationToken cancellationToken);
    /// <summary>Коли почалася наступна зміна працівника після <paramref name="after"/>.</summary>
    Task<DateTime?> NextStartAsync(UserId userId, DateTime after, Guid except, CancellationToken cancellationToken);

    Task AddAsync(WorkShift shift, CancellationToken cancellationToken);
    Task AddEditAsync(WorkShiftEdit edit, CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
}
