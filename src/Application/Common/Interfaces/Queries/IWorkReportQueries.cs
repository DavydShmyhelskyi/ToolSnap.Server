using Domain.Models.Users;
using Domain.Models.WorkReports;

namespace Application.Common.Interfaces.Queries;

public record WorkReportFilter(
    DateTime From,
    DateTime To,
    Guid? UserId = null,
    Guid? LocationId = null,
    string? Status = null);

public interface IWorkReportQueries
{
    /// <summary>Звіти з фото, інструментами, коментарями, автором і об'єктом; новіші вгорі.</summary>
    Task<IReadOnlyList<WorkReport>> ListAsync(WorkReportFilter filter, CancellationToken cancellationToken);

    Task<WorkReport?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Фото звіту разом із метаданими файлу.</summary>
    Task<WorkReportPhoto?> PhotoAsync(Guid photoId, CancellationToken cancellationToken);

    /// <summary>Для синхронізації: власні звіти (усі останні або названі).</summary>
    Task<IReadOnlyList<WorkReport>> OwnAsync(UserId userId, IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);
}
