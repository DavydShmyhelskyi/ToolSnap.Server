using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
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

    public async Task<DetectionJob?> AddWithinLimitAsync(
        DetectionJob job, Guid companyId, DateTime since, int limit, CancellationToken cancellationToken)
    {
        using var transaction = await context.BeginTransactionAsync(cancellationToken);
        await context.LockAsync($"ai-limit:{companyId}", cancellationToken);
        var added = await GetBySessionAsync(job.PhotoSessionId, cancellationToken);
        if (added is null && await CountCreatedSinceAsync(since, cancellationToken) < limit)
        {
            added = await AddOrGetAsync(job, cancellationToken);
            context.AiCalls.Add(AiCall.New(added.Id, added.CreatedAt));
            await context.SaveChangesAsync(cancellationToken);
        }

        transaction.Commit();
        return added;
    }

    public async Task<int> CountCreatedSinceAsync(DateTime since, CancellationToken cancellationToken)
        => await context.AiCalls.CountAsync(x => x.CreatedAt >= since, cancellationToken);

    public async Task<bool> RequeueWithinLimitAsync(
        DetectionJob job, Guid companyId, DateTime since, int limit, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        // Gemini так і не відповів — грошей це не коштувало, тож повтор займає місце тієї ж спроби. Скасоване ж завдання
        // могло вже дістати відповідь: його повтор — нове звернення.
        var unpaid = job.Status is DetectionJobStatuses.Dead or DetectionJobStatuses.Failed;
        return await ReserveAsync(() => job.Requeue(now), job.Id, unpaid, companyId, now, since, limit, cancellationToken);
    }

    public Task RefundCallAsync(Guid subjectId, CancellationToken cancellationToken)
        => context.AiCalls.Where(x => x.SubjectId == subjectId)
            .OrderByDescending(x => x.CreatedAt).Take(1).ExecuteDeleteAsync(cancellationToken);

    public Task<bool> ReserveCallAsync(Action reserve, Guid subjectId, Guid companyId, DateTime now, DateTime since,
        int limit, CancellationToken cancellationToken)
        => ReserveAsync(reserve, subjectId, false, companyId, now, since, limit, cancellationToken);

    private async Task<bool> ReserveAsync(Action reserve, Guid subjectId, bool replacesLast, Guid companyId, DateTime now,
        DateTime since, int limit, CancellationToken cancellationToken)
    {
        using var transaction = await context.BeginTransactionAsync(cancellationToken);
        await context.LockAsync($"ai-limit:{companyId}", cancellationToken);
        if (replacesLast) await RefundCallAsync(subjectId, cancellationToken);
        var free = await CountCreatedSinceAsync(since, cancellationToken) < limit;
        if (free)
        {
            reserve();
            context.AiCalls.Add(AiCall.New(subjectId, now));
            await context.SaveChangesAsync(cancellationToken);
        }

        transaction.Commit();
        return free;
    }

    /// <summary>Ключ advisory-блокування захоплення: усі процеси захоплюють по черзі.</summary>
    private const long ClaimLockKey = 5_284_201_142;

    /// <summary>Скільки найраніших готових завдань розглядати за одне захоплення.</summary>
    private const int ClaimScan = 200;

    public async Task<IReadOnlyList<DetectionJob>> ClaimAsync(
        DateTime now, int take, int perCompany, TimeSpan lease, CancellationToken cancellationToken)
    {
        // Виняток із правила «лише EF» (як і для notification_outbox): SKIP LOCKED і
        // UPDATE ... RETURNING у LINQ не виразити. Усі значення — параметри.
        // Ліміт компанії рахується по всіх процесах (завдання з чинною орендою), тож захоплення
        // йдуть по черзі під advisory-блокуванням транзакції: інакше два процеси одночасно
        // побачили б вільні місця тієї самої компанії. SKIP LOCKED лишається для рядків,
        // які саме зараз змінює скасування чи збереження результату.
        // Черга майже завжди порожня, а питають її щосекунди: тоді досить одного запиту за індексом,
        // без транзакції й блокування.
        if (!await context.DetectionJobs.IgnoreQueryFilters().AnyAsync(
                x => (x.Status == DetectionJobStatuses.Queued && x.NextAttemptAt <= now)
                     || (x.Status == DetectionJobStatuses.Processing && x.LockedUntil < now), cancellationToken))
            return [];

        var leaseUntil = now + lease;
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({ClaimLockKey})", cancellationToken);
        var claimed = await context.DetectionJobs
            .FromSql($"""
                WITH active AS (
                    SELECT company_id, count(*) AS busy FROM detection_jobs
                    WHERE status = {DetectionJobStatuses.Processing} AND locked_until >= {now}
                    GROUP BY company_id),
                candidates AS (
                    SELECT id, company_id, next_attempt_at FROM detection_jobs
                    WHERE (status = {DetectionJobStatuses.Queued} AND next_attempt_at <= {now})
                       OR (status = {DetectionJobStatuses.Processing} AND locked_until < {now})
                    ORDER BY next_attempt_at
                    LIMIT {ClaimScan}
                    FOR UPDATE SKIP LOCKED),
                ranked AS (
                    SELECT c.id, c.next_attempt_at,
                           coalesce(a.busy, 0)
                           + row_number() OVER (PARTITION BY c.company_id ORDER BY c.next_attempt_at) AS slot
                    FROM candidates c LEFT JOIN active a ON a.company_id = c.company_id)
                UPDATE detection_jobs SET status = {DetectionJobStatuses.Processing},
                       locked_until = {leaseUntil}, attempts = attempts + 1
                WHERE id IN (
                    SELECT id FROM ranked WHERE slot <= {perCompany}
                    ORDER BY next_attempt_at
                    LIMIT {take})
                RETURNING *
                """)
            .IgnoreQueryFilters()
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return claimed;
    }

    public Task<string?> FindCachedResultAsync(string imagesHash, Guid exceptJobId, CancellationToken cancellationToken)
        => context.DetectionJobs
            .Where(x => x.ImagesHash == imagesHash && x.Id != exceptJobId
                        && x.Status == DetectionJobStatuses.Succeeded)
            .OrderByDescending(x => x.FinishedAt)
            .Select(x => x.Result)
            .FirstOrDefaultAsync(cancellationToken);

    public Task SaveAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    public async Task<bool> ExtendLeaseAsync(Guid id, int attempt, DateTime lockedUntil,
        CancellationToken cancellationToken)
        => await context.DetectionJobs
            .Where(x => x.Id == id && x.Status == DetectionJobStatuses.Processing && x.Attempts == attempt)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.LockedUntil, lockedUntil), cancellationToken) > 0;

    public Task ReleaseAsync(Guid id, int attempt, DateTime now, CancellationToken cancellationToken)
        => context.DetectionJobs
            .Where(x => x.Id == id && x.Status == DetectionJobStatuses.Processing && x.Attempts == attempt)
            .ExecuteUpdateAsync(u => u
                .SetProperty(x => x.Status, DetectionJobStatuses.Queued)
                .SetProperty(x => x.LockedUntil, (DateTime?)null)
                .SetProperty(x => x.NextAttemptAt, now)
                .SetProperty(x => x.Attempts, x => x.Attempts > 0 ? x.Attempts - 1 : 0), cancellationToken);

    public async Task<bool> CancelAsync(Guid id, DateTime now, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // Фільтр компанії діє й тут: чуже завдання не зачепити.
        var cancelled = await context.DetectionJobs
            // Скасування без мережі могло запізнитися: результат уже є, але власник його не бачив.
            .Where(x => x.Id == id
                        && (x.Status == DetectionJobStatuses.Queued || x.Status == DetectionJobStatuses.Processing
                            || (x.Status == DetectionJobStatuses.Succeeded && x.ResultSeenAt == null)))
            .ExecuteUpdateAsync(u => u
                .SetProperty(x => x.Status, DetectionJobStatuses.Cancelled)
                .SetProperty(x => x.FinishedAt, now)
                .SetProperty(x => x.LockedUntil, (DateTime?)null), cancellationToken) > 0;

        // Скасоване ще в черзі до ШІ не дійшло, тож місце в ліміті звільняється; скасоване під час обробки — ні.
        if (cancelled && await context.DetectionJobs.AnyAsync(x => x.Id == id && x.Attempts == 0, cancellationToken))
            await RefundCallAsync(id, cancellationToken);

        // Push «результат готовий» уже в черзі, але ще не пішов — більше не потрібен.
        var dedupKey = $"detection:{id}";
        if (await context.DetectionJobs.AnyAsync(x => x.Id == id, cancellationToken))
            await context.NotificationOutbox
                .Where(x => x.DedupKey == dedupKey && x.Status == Domain.Models.Notifications.OutboxStatuses.Pending)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(x => x.Status, Domain.Models.Notifications.OutboxStatuses.Skipped)
                    .SetProperty(x => x.LastError, "Розпізнавання скасовано."), cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return cancelled;
    }

    public async Task<bool> SaveIfStillProcessingAsync(DetectionJob job, Func<Task>? alsoInTransaction,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // Блокуємо рядок: скасування, що прийде зараз, дочекається кінця цієї транзакції.
        var current = await context.Database
            .SqlQuery<string>($"SELECT status AS \"Value\" FROM detection_jobs WHERE id = {job.Id} AND attempts = {job.Attempts} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        if (current != DetectionJobStatuses.Processing)
        {
            await transaction.RollbackAsync(cancellationToken);
            context.Entry(job).State = EntityState.Detached;
            return false;
        }

        if (alsoInTransaction is not null)
            await alsoInTransaction();
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}

public class DetectionLimits(ApplicationDbContext context, DetectionSettings settings, ISubscriptionAccess access,
    SubscriptionSettings subscription) : IDetectionLimits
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
    {
        // Без підписки повернення й дії з черги телефона ще приймаються, але платних звернень до ШІ вони не роблять.
        if (subscription.Enforce && (await access.GetAsync(companyId, cancellationToken)).State
            is not (SubscriptionState.Active or SubscriptionState.Grace))
            return 0;

        return await CompanyOverrideAsync(companyId, cancellationToken) ?? await SystemDefaultAsync(cancellationToken);
    }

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
