using Domain.Models.WorkReports;

namespace Application.Common.Interfaces.Repositories;

public interface IWorkReportRepository
{
    Task<WorkReport?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task AddAsync(WorkReport report, CancellationToken cancellationToken);
    Task AddCommentAsync(WorkReportComment comment, CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
}
