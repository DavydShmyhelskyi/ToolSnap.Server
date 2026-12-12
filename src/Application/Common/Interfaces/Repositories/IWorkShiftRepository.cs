using Domain.Models.Users;
using Domain.Models.WorkTime;

namespace Application.Common.Interfaces.Repositories;

/// <summary>Зміни для запису: повертає відстежувані об'єкти разом із перервами.</summary>
public interface IWorkShiftRepository
{
    Task<WorkShift?> GetOpenAsync(UserId userId, CancellationToken cancellationToken);
    Task<WorkShift?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task AddAsync(WorkShift shift, CancellationToken cancellationToken);
    Task AddEditAsync(WorkShiftEdit edit, CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
}
