using Domain.Models.EditPolicy;
using Domain.Models.Users;
using Domain.Models.WorkTime;

namespace Application.Common.Interfaces.Queries;

public interface IWorkShiftQueries
{
    /// <summary>Зміни, що перетинаються з періодом (відкриті — теж), з перервами, працівником і об'єктом.</summary>
    Task<IReadOnlyList<WorkShift>> ListAsync(
        DateTime from, DateTime to, Guid? userId, Guid? locationId, CancellationToken cancellationToken);

    /// <summary>Строк, у який компанія дозволяє правити зміни.</summary>
    Task<CompanyEditPolicy> EditPolicyAsync(Guid companyId, CancellationToken cancellationToken);

    Task<WorkShift?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Зміна працівника, що йшла в мить <paramref name="at"/>.</summary>
    Task<WorkShift?> CoveringAsync(UserId userId, DateTime at, CancellationToken cancellationToken);
    Task<IReadOnlyList<WorkShiftEdit>> EditsAsync(Guid shiftId, CancellationToken cancellationToken);

    /// <summary>Для синхронізації: власні зміни (усі останні або названі).</summary>
    Task<IReadOnlyList<WorkShift>> OwnAsync(UserId userId, IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);
}
