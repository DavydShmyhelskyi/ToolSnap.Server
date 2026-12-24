using Application.Common.Interfaces.Queries;
using Domain.Models.DetectedTools;
using Domain.Models.Locations;
using Domain.Models.PhotoSessions;
using Domain.Models.ToolAssignments;
using Domain.Models.Tools;
using Domain.Models.Users;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class ToolAssignmentQueries(ApplicationDbContext context) : IToolAssignmentQueries
    {
        public async Task<IReadOnlyList<ToolAssignment>> GetAllAsync(CancellationToken cancellationToken)
        {
            return await context.ToolAssignments.AsNoTracking().ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ToolAssignment>> GetPageAsync(int skip, int take, CancellationToken cancellationToken)
        {
            return await context.ToolAssignments.AsNoTracking()
                .OrderByDescending(ta => ta.TakenAt)
                .ThenBy(ta => ta.Id)
                .Skip(skip)
                .Take(take)
                .ToListAsync(cancellationToken);
        }

        public async Task<(IReadOnlyList<ToolAssignment> Page, int Total)> FilterAsync(
            Guid? toolId, Guid? userId, string? state, int skip, int take, CancellationToken cancellationToken)
        {
            var query = context.ToolAssignments.AsNoTracking();
            if (toolId is { } tool)
            {
                var key = new ToolId(tool);
                query = query.Where(a => a.ToolId == key);
            }

            if (userId is { } user)
            {
                var key = new UserId(user);
                query = query.Where(a => a.UserId == key);
            }

            var now = DateTime.UtcNow;
            query = state switch
            {
                "issued" => query.Where(a => a.ReturnedAt == null),
                "overdue" => query.Where(a => a.ReturnedAt == null && a.DueAt < now),
                "returned" => query.Where(a => a.ReturnedAt != null && a.CancelledAt == null),
                _ => query
            };

            var total = await query.CountAsync(cancellationToken);
            var page = await query.OrderByDescending(a => a.TakenAt).ThenBy(a => a.Id)
                .Skip(skip).Take(take).ToListAsync(cancellationToken);
            return (page, total);
        }

        public async Task<int> CountAsync(CancellationToken cancellationToken)
        {
            return await context.ToolAssignments.CountAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ToolAssignment>> GetLatestPerToolAsync(CancellationToken cancellationToken)
        {
            return await LatestAsync(context, context.ToolAssignments.AsNoTracking(), cancellationToken);
        }

        /// <summary>
        /// Відкрита видача, а без неї — та, після якої не було новіших. Два запити, а не «або» в одному:
        /// з «або» PostgreSQL перевіряє кожну видачу окремо (на 120 тисячах — 600 мс замість 50).
        /// </summary>
        internal static async Task<IReadOnlyList<ToolAssignment>> LatestAsync(
            ApplicationDbContext context, IQueryable<ToolAssignment> assignments, CancellationToken cancellationToken)
        {
            var open = await assignments.Where(a => a.ReturnedAt == null).ToListAsync(cancellationToken);
            var last = await assignments
                .Where(a => !context.ToolAssignments.Any(b => b.ToolId == a.ToolId && b.TakenAt > a.TakenAt))
                .ToListAsync(cancellationToken);
            var held = open.Select(a => a.ToolId).ToHashSet();
            return [.. open, .. last.Where(a => !held.Contains(a.ToolId))];
        }

        public async Task<Option<ToolAssignment>> GetByIdAsync(ToolAssignmentId toolId, CancellationToken cancellationToken)
        {
            // Фото пошкодження потрібне ендпоінту, що віддає файл.
            var toolAssignment = await context.ToolAssignments
                .Include(ta => ta.DamagePhoto)
                .FirstOrDefaultAsync(ta => ta.Id == toolId, cancellationToken);
            return toolAssignment != null ? Option<ToolAssignment>.Some(toolAssignment) : Option<ToolAssignment>.None;
        }

        public async Task<IReadOnlyList<ToolAssignment>> GetAllByUserAsync(UserId userId, CancellationToken cancellationToken)
        {
            return await context.ToolAssignments.Where(ta => ta.UserId == userId).ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ToolAssignment>> GetAllByToolAsync(ToolId toolId, CancellationToken cancellationToken)
        {
            return await context.ToolAssignments.Where(ta => ta.ToolId == toolId).ToListAsync(cancellationToken);
        }

        public Task<DateTime?> LastReturnedAtAsync(ToolId toolId, CancellationToken cancellationToken) =>
            context.ToolAssignments
                .Where(ta => ta.ToolId == toolId && ta.CancelledAt == null)
                .MaxAsync(ta => ta.ReturnedAt, cancellationToken);

        public async Task<Option<ToolAssignment>> GetLastByToolAsync(ToolId toolId, CancellationToken cancellationToken)
        {
            var toolAssignment = await context.ToolAssignments
                .Where(ta => ta.ToolId == toolId)
                .OrderByDescending(ta => ta.TakenAt)
                .ThenBy(ta => ta.Id)
                .FirstOrDefaultAsync(cancellationToken);
            return toolAssignment != null ? Option<ToolAssignment>.Some(toolAssignment) : Option<ToolAssignment>.None;
        }

        public async Task<Option<ToolAssignment>> GetActiveByToolAsync(ToolId toolId, CancellationToken cancellationToken)
        {
            var toolAssignment = await context.ToolAssignments
                .FirstOrDefaultAsync(ta => ta.ToolId == toolId && ta.ReturnedAt == null, cancellationToken);
            return toolAssignment != null ? Option<ToolAssignment>.Some(toolAssignment) : Option<ToolAssignment>.None;
        }

        public async Task<IReadOnlyList<ToolAssignment>> GetAllByPhotoSessionAsync(PhotoSessionId photoSessionId, CancellationToken cancellationToken)
        {
            return await context.ToolAssignments
                .Where(ta =>
                    context.DetectedTools.Any(dt =>
                        dt.PhotoSessionId == photoSessionId &&
                        (dt.Id == ta.TakenDetectedToolId ||
                         dt.Id == ta.ReturnedDetectedToolId)))
                .ToListAsync(cancellationToken);
        }
        public async Task<Option<ToolAssignment>> GetLastByUserAndToolAsync(
            UserId userId,
            ToolId toolId,
            CancellationToken cancellationToken)
        {
            var toolAssignment = await context.ToolAssignments
                .Where(ta => ta.UserId == userId && ta.ToolId == toolId)
                .OrderByDescending(ta => ta.TakenAt)
                .ThenBy(ta => ta.Id)
                .FirstOrDefaultAsync(cancellationToken);

            return toolAssignment != null
                ? Option<ToolAssignment>.Some(toolAssignment)
                : Option<ToolAssignment>.None;
        }
        public async Task<Option<ToolAssignment>> GetActiveByUserAndToolAsync(
    UserId userId,
    ToolId toolId,
    CancellationToken cancellationToken)
        {
            var toolAssignment = await context.ToolAssignments
                .Where(ta =>
                    ta.UserId == userId &&
                    ta.ToolId == toolId &&
                    ta.ReturnedAt == null &&
                    ta.ReturnedLocationId == null &&
                    ta.ReturnedDetectedToolId == null)
                .OrderByDescending(ta => ta.TakenAt)
                .ThenBy(ta => ta.Id)
                .FirstOrDefaultAsync(cancellationToken);

            return toolAssignment != null
                ? Option<ToolAssignment>.Some(toolAssignment)
                : Option<ToolAssignment>.None;
        }

        public async Task<IReadOnlyList<ToolAssignment>> GetByRedFlaggedTakenDetectedToolAsync(DetectedToolId takenDetectedToolId, CancellationToken cancellationToken)
        {
            return await context.ToolAssignments.Where(ta => ta.TakenDetectedToolId == takenDetectedToolId).ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ToolAssignment>> GetByRedFlaggeReturnedDetectedToolAsync(DetectedToolId returnedDetectedToolId, CancellationToken cancellationToken)
        {
            return await context.ToolAssignments.Where(ta => ta.ReturnedDetectedToolId == returnedDetectedToolId).ToListAsync(cancellationToken);
        }

        public async Task<Option<ToolAssignment>> GetLastByRedFlaggedTakenDetectedToolAsync(DetectedToolId takenDetectedToolId, CancellationToken cancellationToken)
        {
            var toolAssignment = await context.ToolAssignments
                .Where(ta => ta.TakenDetectedToolId == takenDetectedToolId)
                .OrderByDescending(ta => ta.TakenAt)
                .ThenBy(ta => ta.Id)
                .FirstOrDefaultAsync(cancellationToken);
            return toolAssignment != null ? Option<ToolAssignment>.Some(toolAssignment) : Option<ToolAssignment>.None;
        }

        public async Task<Option<ToolAssignment>> GetLastByRedFlaggeReturnedDetectedToolAsync(DetectedToolId returnedDetectedToolId, CancellationToken cancellationToken)
        {
            var toolAssignment = await context.ToolAssignments
                .Where(ta => ta.ReturnedDetectedToolId == returnedDetectedToolId)
                .OrderByDescending(ta => ta.TakenAt)
                .ThenBy(ta => ta.Id)
                .FirstOrDefaultAsync(cancellationToken);
            return toolAssignment != null ? Option<ToolAssignment>.Some(toolAssignment) : Option<ToolAssignment>.None;
        }

        public async Task<IReadOnlyList<ToolAssignment>> GetNotReturnedByUserAsync(UserId userId, CancellationToken cancellationToken)
        {
            return await context.ToolAssignments.Where(ta => ta.UserId == userId && ta.ReturnedAt == null && ta.ReturnedLocationId == null).ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ToolAssignment>> GetAllOverdueAsync(CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            return await context.ToolAssignments
                .Where(ta => ta.DueAt != null && ta.DueAt < now && ta.ReturnedAt == null)
                .OrderBy(ta => ta.DueAt)
                .ToListAsync(cancellationToken);
        }

        public async Task<bool> IsReminderActualAsync(
            ToolAssignmentId id, UserId userId, string key, CancellationToken cancellationToken) =>
            // Без фільтра компанії: він приєднує tools, а сервіс сповіщень прав на них не має.
            await context.ToolAssignments.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.Id == id && a.ReturnedAt == null
                && a.UserId == userId && a.ReminderSentAt != null && a.DueAt != null, cancellationToken) is { } assignment
            // Поставлені до 23.12.2026 мають у ключі лише номер видачі.
            && (key == assignment.ReminderKey || key == $"deadline:{id.Value}");

        public async Task<IReadOnlyList<ToolAssignment>> GetDueSoonWithoutReminderAsync(
            DateTime threshold,
            CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            return await context.ToolAssignments
                .Where(ta =>
                    ta.DueAt != null &&
                    ta.DueAt > now &&
                    ta.DueAt <= threshold &&
                    ta.ReminderSentAt == null &&
                    ta.ReturnedAt == null)
                .ToListAsync(cancellationToken);
        }
    }
}
