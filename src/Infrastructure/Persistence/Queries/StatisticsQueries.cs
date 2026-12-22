using Application.Common.Interfaces.Queries;
using Domain.Models;
using Domain.Models.ToolLiabilities;
using Domain.Models.Users;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class StatisticsQueries(ApplicationDbContext context) : IStatisticsQueries
    {
        // Борг: відкрите зобов'язання з шкодою чи втратою; сума — відшкодування, а якщо його
        // не задано, то ціна на момент видачі.
        private static readonly ToolLiabilityStatus[] DebtStatuses =
            [ToolLiabilityStatus.Damaged, ToolLiabilityStatus.Lost];

        // Скасована видача — не видача й не повернення.
        private IQueryable<Domain.Models.ToolAssignments.ToolAssignment> Real =>
            context.ToolAssignments.Where(a => a.CancelledAt == null);

        public async Task<CompanyStats> GetCompanyAsync(StatsPeriod period, CancellationToken cancellationToken)
        {
            var (from, to) = (period.From, period.To);
            var now = DateTime.UtcNow;

            var states = await StatesAsync(cancellationToken);
            var toolsTotal = states.Free + states.OnHands + states.Rented + states.Service + states.Lost
                             + states.WrittenOff;

            var current = await Real
                .Where(a => a.ReturnedAt == null)
                .GroupBy(_ => 1)
                .Select(g => new { OnHands = g.Count(), Overdue = g.Count(a => a.DueAt < now) })
                .FirstOrDefaultAsync(cancellationToken);

            var takes = await Real
                .Where(a => a.TakenAt >= from && a.TakenAt < to)
                .GroupBy(_ => 1)
                .Select(g => new { Count = g.Count(), Workers = g.Select(a => a.UserId).Distinct().Count() })
                .FirstOrDefaultAsync(cancellationToken);

            var returned = await Real
                .Where(a => a.ReturnedAt >= from && a.ReturnedAt < to)
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    Count = g.Count(),
                    Damaged = g.Count(a => a.IsDamaged),
                    Seconds = g.Sum(a => (a.ReturnedAt!.Value - a.TakenAt).TotalSeconds)
                })
                .FirstOrDefaultAsync(cancellationToken);

            var debt = await OpenDebts().GroupBy(_ => 1)
                .Select(g => new { Count = g.Count(), Amount = g.Sum(l => l.CompensationAmount ?? l.PriceAtAssignment) })
                .FirstOrDefaultAsync(cancellationToken);

            return new CompanyStats(
                toolsTotal,
                current?.OnHands ?? 0,
                current?.Overdue ?? 0,
                takes?.Count ?? 0,
                returned?.Count ?? 0,
                returned?.Damaged ?? 0,
                takes?.Workers ?? 0,
                Hours(returned?.Seconds, returned?.Count),
                debt?.Count ?? 0,
                debt?.Amount ?? 0,
                await PerDayAsync(period, null, cancellationToken),
                states);
        }

        public async Task<IReadOnlyList<StatsEvent>> GetEventsAsync(int take, CancellationToken cancellationToken)
        {
            var takes = await Real
                .OrderByDescending(a => a.TakenAt).Take(take)
                .Select(a => new StatsEvent(
                    a.Id.Value, "take", a.TakenAt, a.ToolId.Value,
                    a.Tool!.Model!.Brand!.Title, a.Tool.Model.Title, a.Tool.Model.ToolType!.Title,
                    a.User!.FullName, a.TakenLocation!.Name))
                .ToListAsync(cancellationToken);
            var returns = await Real
                .Where(a => a.ReturnedAt != null)
                .OrderByDescending(a => a.ReturnedAt).Take(take)
                .Select(a => new StatsEvent(
                    a.Id.Value, a.IsDamaged ? "damage" : "return", a.ReturnedAt!.Value, a.ToolId.Value,
                    a.Tool!.Model!.Brand!.Title, a.Tool.Model.Title, a.Tool.Model.ToolType!.Title,
                    a.User!.FullName, a.ReturnedLocation!.Name))
                .ToListAsync(cancellationToken);

            return takes.Concat(returns).OrderByDescending(e => e.At).Take(take).ToList();
        }

        private async Task<ToolStates> StatesAsync(CancellationToken cancellationToken)
        {
            var rows = await context.Tools
                .Join(context.ToolStatuses, t => t.ToolStatusId, s => s.Id, (t, s) => new
                {
                    s.Title,
                    Held = Real.Any(a => a.ToolId == t.Id && a.ReturnedAt == null),
                    Rented = context.RentalItems.Any(i => i.ToolId == t.Id && i.ReturnedAt == null)
                })
                .GroupBy(x => new { x.Title, x.Held, x.Rented })
                .Select(g => new { g.Key.Title, g.Key.Held, g.Key.Rented, Count = g.Count() })
                .ToListAsync(cancellationToken);

            int Marked(string title) => rows.Where(r => r.Title == title).Sum(r => r.Count);
            var unmarked = rows.Where(r => !SystemEntries.BlockedToolStatuses.Contains(r.Title)).ToList();
            return new ToolStates(
                unmarked.Where(r => !r.Held && !r.Rented).Sum(r => r.Count),
                unmarked.Where(r => r.Held).Sum(r => r.Count),
                unmarked.Where(r => !r.Held && r.Rented).Sum(r => r.Count),
                Marked(SystemEntries.BlockedToolStatuses[0]),
                Marked(SystemEntries.BlockedToolStatuses[1]),
                Marked(SystemEntries.BlockedToolStatuses[2]));
        }

        public async Task<IReadOnlyList<LocationStats>> GetLocationsAsync(
            StatsPeriod period, CancellationToken cancellationToken)
        {
            var (from, to) = (period.From, period.To);
            var now = DateTime.UtcNow;

            var locations = await context.Locations.AsNoTracking()
                .Select(l => new { l.Id, l.Name })
                .ToListAsync(cancellationToken);

            // Видачі й поточні залишки — за місцем видачі.
            var taken = (await Real
                .GroupBy(a => a.TakenLocationId)
                .Select(g => new
                {
                    Id = g.Key,
                    Takes = g.Count(a => a.TakenAt >= from && a.TakenAt < to),
                    OnHands = g.Count(a => a.ReturnedAt == null),
                    Overdue = g.Count(a => a.ReturnedAt == null && a.DueAt < now),
                    ReturnedCount = g.Count(a => a.ReturnedAt >= from && a.ReturnedAt < to),
                    Seconds = g.Sum(a => a.ReturnedAt >= from && a.ReturnedAt < to
                        ? (a.ReturnedAt!.Value - a.TakenAt).TotalSeconds
                        : 0)
                })
                .ToListAsync(cancellationToken)).ToDictionary(x => x.Id);

            // Повернення й пошкодження — за місцем повернення.
            var returned = (await Real
                .Where(a => a.ReturnedAt >= from && a.ReturnedAt < to && a.ReturnedLocationId != null)
                .GroupBy(a => a.ReturnedLocationId)
                .Select(g => new { Id = g.Key!, Count = g.Count(), Damaged = g.Count(a => a.IsDamaged) })
                .ToListAsync(cancellationToken)).ToDictionary(x => x.Id);

            return locations
                .Select(l =>
                {
                    taken.TryGetValue(l.Id, out var t);
                    returned.TryGetValue(l.Id, out var r);
                    return new LocationStats(
                        l.Id.Value, l.Name,
                        t?.Takes ?? 0, r?.Count ?? 0, t?.OnHands ?? 0, t?.Overdue ?? 0, r?.Damaged ?? 0,
                        Hours(t?.Seconds, t?.ReturnedCount));
                })
                .Where(l => l.Takes + l.Returns + l.OnHands > 0)
                .OrderByDescending(l => l.Takes)
                .ThenBy(l => l.Name)
                .ToList();
        }

        public async Task<IReadOnlyList<WorkerStats>> GetWorkersAsync(
            StatsPeriod period, CancellationToken cancellationToken) =>
            await WorkersAsync(null, period, cancellationToken);

        public async Task<WorkerCard?> GetWorkerAsync(
            Guid userId, StatsPeriod period, CancellationToken cancellationToken)
        {
            var worker = (await WorkersAsync(userId, period, cancellationToken)).FirstOrDefault();
            return worker is null
                ? null
                : new WorkerCard(worker, await PerDayAsync(period, userId, cancellationToken));
        }

        private async Task<List<WorkerStats>> WorkersAsync(
            Guid? only, StatsPeriod period, CancellationToken cancellationToken)
        {
            var (from, to) = (period.From, period.To);
            var now = DateTime.UtcNow;

            var onlyId = only is { } one ? new UserId(one) : (UserId?)null;

            var usersQuery = context.Users.AsNoTracking();
            var assignments = Real;
            var liabilities = OpenDebts();
            if (onlyId is { } id)
            {
                usersQuery = usersQuery.Where(u => u.Id == id);
                assignments = assignments.Where(a => a.UserId == id);
                liabilities = liabilities.Where(l => l.UserId == id);
            }

            var users = (await usersQuery
                .Select(u => new { u.Id, u.FullName })
                .ToListAsync(cancellationToken))
                .Select(u => new { Id = u.Id.Value, u.FullName }).ToList();

            var rows = (await assignments
                .GroupBy(a => a.UserId)
                .Select(g => new
                {
                    Id = g.Key,
                    Takes = g.Count(a => a.TakenAt >= from && a.TakenAt < to),
                    Returns = g.Count(a => a.ReturnedAt >= from && a.ReturnedAt < to),
                    OnHands = g.Count(a => a.ReturnedAt == null),
                    Overdue = g.Count(a => a.ReturnedAt == null && a.DueAt < now),
                    Damaged = g.Count(a => a.IsDamaged && a.ReturnedAt >= from && a.ReturnedAt < to),
                    Seconds = g.Sum(a => a.ReturnedAt >= from && a.ReturnedAt < to
                        ? (a.ReturnedAt!.Value - a.TakenAt).TotalSeconds
                        : 0),
                    Last = g.Max(a => a.ReturnedAt ?? a.TakenAt)
                })
                .ToListAsync(cancellationToken)).ToDictionary(x => x.Id);

            var debts = (await liabilities
                .GroupBy(l => l.UserId)
                .Select(g => new
                {
                    Id = g.Key,
                    Count = g.Count(),
                    Amount = g.Sum(l => l.CompensationAmount ?? l.PriceAtAssignment)
                })
                .ToListAsync(cancellationToken)).ToDictionary(x => x.Id);

            return users
                .Select(u =>
                {
                    rows.TryGetValue(new UserId(u.Id), out var r);
                    debts.TryGetValue(new UserId(u.Id), out var d);
                    return new WorkerStats(
                        u.Id, u.FullName,
                        r?.Takes ?? 0, r?.Returns ?? 0, r?.OnHands ?? 0, r?.Overdue ?? 0, r?.Damaged ?? 0,
                        Hours(r?.Seconds, r?.Returns), d?.Count ?? 0, d?.Amount ?? 0, r?.Last);
                })
                .OrderByDescending(w => w.Takes)
                .ThenByDescending(w => w.OnHands)
                .ThenBy(w => w.FullName)
                .ToList();
        }

        private IQueryable<Domain.Models.ToolLiabilities.ToolLiability> OpenDebts() =>
            context.ToolLiabilities.Where(l => l.ClosedAt == null && DebtStatuses.Contains(l.Status));

        private async Task<IReadOnlyList<StatsDay>> PerDayAsync(
            StatsPeriod period, Guid? userId, CancellationToken cancellationToken)
        {
            var (from, to) = (period.From, period.To);
            var assignments = userId is { } one
                ? Real.Where(a => a.UserId == new UserId(one))
                : Real;

            var takes = await assignments
                .Where(a => a.TakenAt >= from && a.TakenAt < to)
                .GroupBy(a => a.TakenAt.Date)
                .Select(g => new { Day = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);
            var returns = await assignments
                .Where(a => a.ReturnedAt >= from && a.ReturnedAt < to)
                .GroupBy(a => a.ReturnedAt!.Value.Date)
                .Select(g => new { Day = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);

            return takes.Select(t => t.Day).Union(returns.Select(r => r.Day))
                .Order()
                .Select(day => new StatsDay(
                    DateOnly.FromDateTime(day),
                    takes.FirstOrDefault(t => t.Day == day)?.Count ?? 0,
                    returns.FirstOrDefault(r => r.Day == day)?.Count ?? 0))
                .ToList();
        }

        private static double? Hours(double? seconds, int? count) =>
            count is > 0 && seconds is { } s ? Math.Round(s / 3600 / count.Value, 1) : null;
    }
}
