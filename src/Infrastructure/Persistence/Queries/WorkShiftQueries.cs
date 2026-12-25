using Application.Common.Interfaces.Queries;
using Domain.Models.EditPolicy;
using Domain.Models.Locations;
using Domain.Models.Users;
using Domain.Models.WorkTime;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class WorkShiftQueries(ApplicationDbContext context) : IWorkShiftQueries
    {
        /// <summary>Скільки днів власних змін тримає телефон.</summary>
        private const int PhoneDays = 93;

        private IQueryable<WorkShift> Shifts =>
            context.WorkShifts.AsNoTracking()
                .Include(s => s.Breaks)
                .Include(s => s.User)
                .Include(s => s.Location);

        public async Task<IReadOnlyList<WorkShift>> ListAsync(
            DateTime from, DateTime to, Guid? userId, Guid? locationId, CancellationToken cancellationToken)
        {
            var query = Shifts.Where(s => s.StartedAt < to && (s.EndedAt == null || s.EndedAt > from));
            if (userId is { } user)
                query = query.Where(s => s.UserId == new UserId(user));
            if (locationId is { } location)
                query = query.Where(s => s.LocationId == new LocationId(location));

            return await query.OrderBy(s => s.StartedAt).ToListAsync(cancellationToken);
        }

        public async Task<CompanyEditPolicy> EditPolicyAsync(Guid companyId, CancellationToken cancellationToken) =>
            await context.CompanyEditPolicies.AsNoTracking()
                .FirstOrDefaultAsync(p => p.CompanyId == companyId, cancellationToken)
            ?? new CompanyEditPolicy { CompanyId = companyId };

        public Task<WorkShift?> GetAsync(Guid id, CancellationToken cancellationToken) =>
            Shifts.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        public Task<WorkShift?> CoveringAsync(UserId userId, DateTime at, CancellationToken cancellationToken) =>
            context.WorkShifts.AsNoTracking()
                .Where(s => s.UserId == userId && s.StartedAt <= at && (s.EndedAt == null || s.EndedAt >= at))
                .OrderByDescending(s => s.StartedAt)
                .FirstOrDefaultAsync(cancellationToken);

        public async Task<IReadOnlyList<WorkShiftEdit>> EditsAsync(Guid shiftId, CancellationToken cancellationToken) =>
            await context.WorkShiftEdits.AsNoTracking()
                .Include(e => e.Editor)
                .Where(e => e.ShiftId == shiftId)
                .OrderBy(e => e.EditedAt)
                .ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<WorkShift>> OwnAsync(
            UserId userId, IReadOnlyList<Guid>? ids, CancellationToken cancellationToken)
        {
            var query = context.WorkShifts.AsNoTracking().Include(s => s.Breaks).Where(s => s.UserId == userId);
            if (ids is null)
            {
                var since = DateTime.UtcNow.AddDays(-PhoneDays);
                query = query.Where(s => s.StartedAt >= since || s.EndedAt == null);
            }
            else
            {
                query = query.Where(s => ids.Contains(s.Id));
            }

            return await query.OrderByDescending(s => s.StartedAt).ToListAsync(cancellationToken);
        }
    }
}
