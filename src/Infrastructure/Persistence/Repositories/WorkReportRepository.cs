using Application.Common.Interfaces.Repositories;
using Domain.Models.WorkReports;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories
{
    public class WorkReportRepository(ApplicationDbContext context) : IWorkReportRepository
    {
        public Task<WorkReport?> GetAsync(Guid id, CancellationToken cancellationToken) =>
            context.WorkReports.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        public async Task AddAsync(WorkReport report, CancellationToken cancellationToken) =>
            await context.WorkReports.AddAsync(report, cancellationToken);

        public async Task AddCommentAsync(WorkReportComment comment, CancellationToken cancellationToken) =>
            await context.WorkReportComments.AddAsync(comment, cancellationToken);

        public Task SaveAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
    }
}
