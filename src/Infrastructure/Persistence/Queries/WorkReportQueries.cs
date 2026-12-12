using Application.Common.Interfaces.Queries;
using Domain.Models.Locations;
using Domain.Models.Users;
using Domain.Models.WorkReports;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class WorkReportQueries(ApplicationDbContext context) : IWorkReportQueries
    {
        /// <summary>Скільки днів власних звітів тримає телефон.</summary>
        private const int PhoneDays = 93;

        private IQueryable<WorkReport> Reports =>
            context.WorkReports.AsNoTracking()
                .Include(r => r.User)
                .Include(r => r.Location)
                .Include(r => r.Reviewer)
                .Include(r => r.Photos)
                .Include(r => r.Tools)
                .Include(r => r.Comments).ThenInclude(c => c.Author)
                .AsSplitQuery();

        public async Task<IReadOnlyList<WorkReport>> ListAsync(
            WorkReportFilter filter, CancellationToken cancellationToken)
        {
            var query = Reports.Where(r => r.OccurredAt >= filter.From && r.OccurredAt < filter.To);
            if (filter.UserId is { } user)
                query = query.Where(r => r.UserId == new UserId(user));
            if (filter.LocationId is { } location)
                query = query.Where(r => r.LocationId == new LocationId(location));
            if (!string.IsNullOrWhiteSpace(filter.Status))
                query = query.Where(r => r.Status == filter.Status);

            return await query.OrderByDescending(r => r.OccurredAt).ToListAsync(cancellationToken);
        }

        public Task<WorkReport?> GetAsync(Guid id, CancellationToken cancellationToken) =>
            Reports.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        public Task<WorkReportPhoto?> PhotoAsync(Guid photoId, CancellationToken cancellationToken) =>
            context.WorkReportPhotos.AsNoTracking()
                .Include(p => p.File)
                .FirstOrDefaultAsync(p => p.Id == photoId, cancellationToken);

        public async Task<IReadOnlyList<WorkReport>> OwnAsync(
            UserId userId, IReadOnlyList<Guid>? ids, CancellationToken cancellationToken)
        {
            var query = Reports.Where(r => r.UserId == userId);
            if (ids is null)
            {
                var since = DateTime.UtcNow.AddDays(-PhoneDays);
                query = query.Where(r => r.OccurredAt >= since);
            }
            else
            {
                query = query.Where(r => ids.Contains(r.Id));
            }

            return await query.OrderByDescending(r => r.OccurredAt).ToListAsync(cancellationToken);
        }
    }
}
