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

        public async Task AddAsync(WorkShift shift, CancellationToken cancellationToken) =>
            await context.WorkShifts.AddAsync(shift, cancellationToken);

        public async Task AddEditAsync(WorkShiftEdit edit, CancellationToken cancellationToken) =>
            await context.WorkShiftEdits.AddAsync(edit, cancellationToken);

        public Task SaveAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
    }
}
