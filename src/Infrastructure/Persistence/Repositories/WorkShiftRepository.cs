using Application.Common.Interfaces.Repositories;
using Domain.Models.Users;
using Domain.Models.WorkTime;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories
{
    public class WorkShiftRepository(ApplicationDbContext context) : IWorkShiftRepository
    {
        public Task<WorkShift?> GetOpenAsync(UserId userId, CancellationToken cancellationToken) =>
            context.WorkShifts.Include(s => s.Breaks)
                .FirstOrDefaultAsync(s => s.UserId == userId && s.EndedAt == null, cancellationToken);

        public Task<WorkShift?> GetAsync(Guid id, CancellationToken cancellationToken) =>
            context.WorkShifts.Include(s => s.Breaks)
                .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        public Task<bool> OverlapsAsync(UserId userId, DateTime start, DateTime? end, Guid? except,
            CancellationToken cancellationToken) =>
            context.WorkShifts.AnyAsync(s => s.UserId == userId && s.Id != except
                && (end == null || s.StartedAt < end) && (s.EndedAt == null || s.EndedAt > start), cancellationToken);

        public Task<DateTime?> NextStartAsync(
            UserId userId, DateTime after, Guid except, CancellationToken cancellationToken) =>
            context.WorkShifts.Where(s => s.UserId == userId && s.Id != except && s.StartedAt >= after)
                .MinAsync(s => (DateTime?)s.StartedAt, cancellationToken);

        public async Task AddAsync(WorkShift shift, CancellationToken cancellationToken) =>
            await context.WorkShifts.AddAsync(shift, cancellationToken);

        public async Task AddEditAsync(WorkShiftEdit edit, CancellationToken cancellationToken) =>
            await context.WorkShiftEdits.AddAsync(edit, cancellationToken);

        public Task SaveAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
    }
}
