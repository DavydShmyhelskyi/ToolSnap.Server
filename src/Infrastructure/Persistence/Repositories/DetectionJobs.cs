using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Common.Settings;
using Domain.Models.Detection;
using Domain.Models.PhotoSessions;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class DetectionJobs(ApplicationDbContext context) : IDetectionJobs
{
    public Task<DetectionJob?> GetAsync(Guid id, CancellationToken cancellationToken)
        => context.DetectionJobs.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<DetectionJob?> ReadAsync(Guid id, CancellationToken cancellationToken)
        => context.DetectionJobs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task MarkSeenAsync(Guid id, DateTime now, CancellationToken cancellationToken)
        => context.DetectionJobs
            .Where(x => x.Id == id && x.ResultSeenAt == null && x.Status == DetectionJobStatuses.Succeeded)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.ResultSeenAt, now), cancellationToken);

    public Task<DetectionJob?> GetBySessionAsync(PhotoSessionId sessionId, CancellationToken cancellationToken)
        => context.DetectionJobs.FirstOrDefaultAsync(x => x.PhotoSessionId == sessionId, cancellationToken);

    public async Task<DetectionJob> AddOrGetAsync(DetectionJob job, CancellationToken cancellationToken)
    {
        try
        {
            await context.DetectionJobs.AddAsync(job, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return job;
        }
        catch (Exception ex) when (UniqueViolation.Is(ex))
        {
            // Паралельний запит для тієї самої сесії встиг раніше.
            context.Entry(job).State = EntityState.Detached;
            return await context.DetectionJobs.FirstAsync(x => x.PhotoSessionId == job.PhotoSessionId, cancellationToken);
        }
    }

    public Task<int> CountCreatedSinceAsync(DateTime since, CancellationToken cancellationToken)
        => context.DetectionJobs.CountAsync(x => x.CreatedAt >= since, cancellationToken);

    public async Task<IReadOnlyList<DetectionJob>> ClaimAsync(
        DateTime now, int take, TimeSpan lease, CancellationToken cancellationToken)
    {
        // Виняток із правила «лише EF» (як і для notification_outbox): SKIP LOCKED і
        // UPDATE ... RETURNING у LINQ не виразити. Усі значення — параметри.
        var leaseUntil = now + lease;
        return await context.DetectionJobs
            .FromSql($"""
                UPDATE detection_jobs SET status = {DetectionJobStatuses.Processing},
                       locked_until = {leaseUntil}, attempts = attempts + 1
                WHERE id IN (
                    SELECT id FROM detection_jobs
                    WHERE (status = {DetectionJobStatuses.Queued} AND next_attempt_at <= {now})
                       OR (status = {DetectionJobStatuses.Processing} AND locked_until < {now})
                    ORDER BY next_attempt_at
                    FOR UPDATE SKIP LOCKED
                    LIMIT {take})
                RETURNING *
                """)
            .IgnoreQueryFilters()
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public Task<string?> FindCachedResultAsync(string imagesHash, Guid exceptJobId, CancellationToken cancellationToken)
        => context.DetectionJobs
            .Where(x => x.ImagesHash == imagesHash && x.Id != exceptJobId
                        && x.Status == DetectionJobStatuses.Succeeded)
            .OrderByDescending(x => x.FinishedAt)
            .Select(x => x.Result)
            .FirstOrDefaultAsync(cancellationToken);

    public Task SaveAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}

public class DetectionLimits(ApplicationDbContext context, DetectionSettings settings) : IDetectionLimits
{
    public async Task<int> SystemDefaultAsync(CancellationToken cancellationToken)
    {
        var stored = await context.SystemSettings.AsNoTracking()
            .Where(x => x.Key == SystemSetting.DetectionDailyLimit)
            .Select(x => x.Value)
            .FirstOrDefaultAsync(cancellationToken);
        return int.TryParse(stored, out var value) ? value : settings.DefaultDailyLimit;
    }

    public async Task SetSystemDefaultAsync(int dailyLimit, CancellationToken cancellationToken)
    {
        var value = dailyLimit.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var row = await context.SystemSettings.FirstOrDefaultAsync(x => x.Key == SystemSetting.DetectionDailyLimit,
            cancellationToken);
        if (row is null)
            await context.SystemSettings.AddAsync(SystemSetting.New(SystemSetting.DetectionDailyLimit, value),
                cancellationToken);
        else
            row.Change(value);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<int?> CompanyOverrideAsync(Guid companyId, CancellationToken cancellationToken)
        => await context.CompanyDetectionLimits.AsNoTracking()
            .Where(x => x.CompanyId == companyId)
            .Select(x => (int?)x.DailyLimit)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task SetCompanyAsync(Guid companyId, int dailyLimit, CancellationToken cancellationToken)
    {
        var row = await context.CompanyDetectionLimits.FirstOrDefaultAsync(x => x.CompanyId == companyId,
            cancellationToken);
        if (row is null)
            await context.CompanyDetectionLimits.AddAsync(CompanyDetectionLimit.New(companyId, dailyLimit),
                cancellationToken);
        else
            row.Change(dailyLimit);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> RemoveCompanyAsync(Guid companyId, CancellationToken cancellationToken)
        => await context.CompanyDetectionLimits.Where(x => x.CompanyId == companyId)
            .ExecuteDeleteAsync(cancellationToken) > 0;

    public async Task<int> EffectiveAsync(Guid companyId, CancellationToken cancellationToken)
        => await CompanyOverrideAsync(companyId, cancellationToken) ?? await SystemDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<CompanyLimitRow>> CompaniesAsync(CancellationToken cancellationToken)
        => await context.Companies.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CompanyLimitRow(
                c.Id,
                c.Name,
                context.CompanyDetectionLimits.Where(l => l.CompanyId == c.Id).Select(l => (int?)l.DailyLimit)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);

    public Task<bool> CompanyExistsAsync(Guid companyId, CancellationToken cancellationToken)
        => context.Companies.AnyAsync(c => c.Id == companyId, cancellationToken);
}
