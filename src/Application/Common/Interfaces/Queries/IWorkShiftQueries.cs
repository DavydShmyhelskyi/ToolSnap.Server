using Domain.Models.Users;
using Domain.Models.WorkTime;

namespace Application.Common.Interfaces.Queries;

public interface IWorkShiftQueries
{
    /// <summary>Зміни, що перетинаються з періодом (відкриті — теж), з перервами, працівником і об'єктом.</summary>
    Task<IReadOnlyList<WorkShift>> ListAsync(
        DateTime from, DateTime to, Guid? userId, Guid? locationId, CancellationToken cancellationToken);

    Task<WorkShift?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<WorkShiftEdit>> EditsAsync(Guid shiftId, CancellationToken cancellationToken);

    /// <summary>Для синхронізації: власні зміни (усі останні або названі).</summary>
    Task<IReadOnlyList<WorkShift>> OwnAsync(UserId userId, IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);
}
