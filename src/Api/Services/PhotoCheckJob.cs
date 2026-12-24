using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Common.Localization;
using Application.Common.Settings;
using Application.Entities.PhotoSessions.Commands;
using Domain.Models.Notifications;
using Domain.Models.PhotoChecks;
using Domain.Models.Roles;
using Domain.Models.Tools;
using Domain.Models.Users;
using Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ToolSnap.Detection;
using ToolSnap.Detection.Models;

namespace Api.Services;

/// <summary>
/// Перевіряє фото видач, повернень і прийнятих передач уже після самої дії: спершу чи на знімку вибраний
/// інструмент (розпізнавання — у черзі <c>detection_jobs</c>), потім чи немає нових пошкоджень порівняно з
/// попереднім фото. Працює завжди в API, де живуть правила й ключ Gemini для порівнянь. Кілька екземплярів не
/// заважають один одному: запис захоплюється через <c>SKIP LOCKED</c> з орендою.
/// </summary>
public class PhotoCheckJob(
    IServiceScopeFactory scopeFactory, NotificationSettings notifications, ILogger<PhotoCheckJob> logger)
    : BackgroundService
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(10);
    private const int Batch = 5;

    /// <summary>Стільки фото з кожного боку: далі відповідь дорожчає, а не точнішає.</summary>
    private const int PhotosPerSide = 3;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var done = 0;
            try
            {
                done = await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Збій перевірки фото.");
            }

            if (done < Batch) await Task.Delay(Pause, stoppingToken);
        }
    }

    /// <param name="at">Час проходу: тести зсувають годинник.</param>
    /// <returns>Скільки записів узято в роботу.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken, DateTime? at = null)
    {
        var now = at ?? DateTime.UtcNow;
        var claimed = await ClaimAsync(now, cancellationToken);
        // У межах компанії — по черзі: кілька інструментів з одного фото беруть одну відповідь.
        await Task.WhenAll(claimed.GroupBy(check => check.CompanyId).Select(async company =>
        {
            foreach (var check in company)
                await ProcessAsync(check.Id, check.CompanyId, now, cancellationToken);
        }));
        return claimed.Count;
    }

    private async Task<IReadOnlyList<(Guid Id, Guid CompanyId)>> ClaimAsync(DateTime now, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        scope.ServiceProvider.GetRequiredService<ITenantControl>().DisableIsolation();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        // Черга майже завжди порожня: тоді досить одного запиту за індексом.
        if (!await context.PhotoChecks.AnyAsync(x => x.Status == PhotoCheckStatuses.Waiting
                && x.NextAttemptAt <= now && (x.LockedUntil == null || x.LockedUntil < now), ct))
            return [];

        // Сирий SQL — той самий виняток, що й для інших черг: SKIP LOCKED у LINQ не виразити.
        var until = now + Lease;
        var rows = await context.PhotoChecks.FromSql($"""
                UPDATE photo_checks SET locked_until = {until}
                WHERE id IN (
                    SELECT id FROM photo_checks
                    WHERE status = {PhotoCheckStatuses.Waiting} AND next_attempt_at <= {now}
                      AND (locked_until IS NULL OR locked_until < {now})
                    ORDER BY next_attempt_at
                    LIMIT {Batch}
                    FOR UPDATE SKIP LOCKED)
                RETURNING *
                """).IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        return rows.Select(x => (x.Id, x.CompanyId)).ToList();
    }

    private async Task ProcessAsync(Guid id, Guid companyId, DateTime now, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        // Компанія — явно із запису: фото, каталог і ліміт лише її.
        scope.ServiceProvider.GetRequiredService<ITenantControl>().UseCompany(companyId);
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var check = await context.PhotoChecks.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (check is not { Status: PhotoCheckStatuses.Waiting }) return;

        try
        {
            await CheckAsync(scope.ServiceProvider, context, check, now, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Перевірка фото {CheckId} не вдалася.", id);
            context.ChangeTracker.Clear();
            var again = await context.PhotoChecks.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (again is not { Status: PhotoCheckStatuses.Waiting }) return;
            again.Wait(PhotoCheckWaits.Unavailable, now);
            await context.SaveChangesAsync(ct);
        }
    }

    private async Task CheckAsync(IServiceProvider services, ApplicationDbContext context, PhotoCheck check,
        DateTime now, CancellationToken ct)
    {
        var evidence = services.GetRequiredService<IActionEvidence>();
        var identity = await evidence.IdentifyAsync(check, ct);
        switch (identity.State)
        {
            case PhotoIdentityState.Pending:
                check.Wait(PhotoCheckWaits.Queue, now, now + Pause);
                await context.SaveChangesAsync(ct);
                return;
            case PhotoIdentityState.Limit or PhotoIdentityState.Unavailable when check.GaveUp(now):
                break;
            case PhotoIdentityState.Limit:
                check.Wait(PhotoCheckWaits.Limit, now, StartOfTomorrow(now));
                await context.SaveChangesAsync(ct);
                return;
            case PhotoIdentityState.Unavailable:
                check.Wait(PhotoCheckWaits.Unavailable, now);
                await context.SaveChangesAsync(ct);
                return;
        }

        check.Recognized(identity.State == PhotoIdentityState.Other, identity.Seen);
        // Інший предмет порівнювати нема з чим, і запит був би марний.
        if (identity.State != PhotoIdentityState.Other && check is { PreviousSessionId: not null, Comparable: null }
            && await CompareAsync(services, context, check, now, ct) is { } wait && !check.GaveUp(now))
        {
            check.Wait(wait, now, wait switch
            {
                PhotoCheckWaits.Limit => StartOfTomorrow(now),
                PhotoCheckWaits.Queue => now + Pause,
                _ => null
            });
            await context.SaveChangesAsync(ct);
            if (wait != PhotoCheckWaits.Queue) await evidence.MarkNotVerifiedAsync(check, true, ct);
            return;
        }

        var verified = identity.State is PhotoIdentityState.Same or PhotoIdentityState.Other
                       && (check.PreviousSessionId is null || check.Comparable is not null || check.Mismatch);
        // Завершеною перевірка стає останньою: після збою посередині її повторять, а ключі сповіщень не дадуть дублів.
        if (check.Mismatch || check.Damaged) await NotifyAsync(services, context, check, ct);
        if (verified) await evidence.MarkNotVerifiedAsync(check, false, ct);
        check.Finish(verified, now);
        await context.SaveChangesAsync(ct);
    }

    /// <returns>Причина, чому порівняння відкладено; <c>null</c> — готово або порівнювати нічого.</returns>
    private async Task<string?> CompareAsync(IServiceProvider services, ApplicationDbContext context, PhotoCheck check,
        DateTime now, CancellationToken ct)
    {
        var before = await PhotosAsync(services, check.PreviousSessionId!.Value, ct);
        var after = await PhotosAsync(services, check.PhotoSessionId, ct);
        var hash = Hash(before, after);
        if (before.Count == 0 || after.Count == 0 || Same(before, after))
        {
            check.Compared(hash, false, "[]", false);
            return null;
        }

        if (await KnownAsync(context, check, hash, ct) is { } known)
        {
            Save(services, check, hash, known.Comparable, known.Findings);
            return null;
        }

        // Інший екземпляр саме порівнює ці фото: дочекаємось його відповіді.
        if (await context.PhotoChecks.AnyAsync(x => x.Id != check.Id && x.PhotosHash == hash && x.ComparedAt != null
                && x.Comparable == null && x.LockedUntil > now, ct))
            return PhotoCheckWaits.Queue;

        var limit = await services.GetRequiredService<IDetectionLimits>().EffectiveAsync(check.CompanyId, ct);
        if (!await services.GetRequiredService<IDetectionJobs>().ReserveCallAsync(
                () => check.Reserve(hash, now), check.Id, check.CompanyId, now, StartOfToday(now), limit, ct))
            return PhotoCheckWaits.Limit;

        try
        {
            var result = await services.GetRequiredService<GeminiService>().CompareAsync(before, after, ct);
            Save(services, check, hash, result.Comparable, JsonSerializer.Serialize(result.Findings, JsonSerializerOptions.Web));
            return null;
        }
        catch (Exception ex) when (ex is HttpRequestException or GeminiRateLimitedException or JsonException
                                       or KeyNotFoundException or InvalidOperationException
                                   || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            logger.LogWarning(ex, "Порівняння фото для перевірки {CheckId} відкладено.", check.Id);
            check.Release();
            // Нечитабельна чи запізніла відповідь уже могла коштувати грошей; збій і відмова Google — ні.
            if (ex is HttpRequestException or GeminiRateLimitedException)
                await services.GetRequiredService<IDetectionJobs>().RefundCallAsync(check.Id, ct);
            return PhotoCheckWaits.Unavailable;
        }
    }

    private static void Save(IServiceProvider services, PhotoCheck check, string hash, bool comparable, string findings)
    {
        var threshold = services.GetRequiredService<AttentionSettings>().DamageConfidence;
        check.Compared(hash, comparable, findings, comparable && Findings(findings).Any(f => f.Confidence >= threshold));
    }

    /// <summary>
    /// Ті самі фото вже порівнювали: в іншій перевірці або кнопкою в репорті про пошкодження. Удруге їх не надсилаємо.
    /// </summary>
    private static async Task<(bool Comparable, string Findings)?> KnownAsync(
        ApplicationDbContext context, PhotoCheck check, string hash, CancellationToken ct)
    {
        var other = await context.PhotoChecks.AsNoTracking()
            .Where(x => x.Id != check.Id && x.PhotosHash == hash && x.Comparable != null)
            .Select(x => new { x.Comparable, x.Findings }).FirstOrDefaultAsync(ct);
        if (other is not null) return (other.Comparable!.Value, other.Findings ?? "[]");
        var report = await context.PhotoComparisons.AsNoTracking()
            .Where(x => x.BeforeSessionId == check.PreviousSessionId && x.AfterSessionId == check.PhotoSessionId)
            .Select(x => new { x.Comparable, x.Findings }).FirstOrDefaultAsync(ct);
        return report is null ? null : (report.Comparable, report.Findings);
    }

    private static async Task<List<(string FileName, byte[] Content)>> PhotosAsync(
        IServiceProvider services, Guid session, CancellationToken ct) =>
        (await services.GetRequiredService<ISender>().Send(new GetPhotoFilesBySessionCommand { PhotoSessionId = session }, ct))
        .Match(files => files, _ => (IReadOnlyList<(string FileName, byte[] Content)>)[]).Take(PhotosPerSide).ToList();

    private static bool Same(List<(string FileName, byte[] Content)> a, List<(string FileName, byte[] Content)> b) =>
        a.Count == b.Count && !a.Where((photo, i) => !photo.Content.AsSpan().SequenceEqual(b[i].Content)).Any();

    private static string Hash(List<(string FileName, byte[] Content)> before,
        List<(string FileName, byte[] Content)> after)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(Encoding.UTF8.GetBytes(PhotoComparisonResult.Prompt));
        foreach (var photo in before) sha.AppendData(SHA256.HashData(photo.Content));
        sha.AppendData("|"u8);
        foreach (var photo in after) sha.AppendData(SHA256.HashData(photo.Content));
        return Convert.ToHexStringLower(sha.GetHashAndReset());
    }

    public static IReadOnlyList<ComparisonFinding> Findings(string? json) => json is null
        ? [] : JsonSerializer.Deserialize<List<ComparisonFinding>>(json, JsonSerializerOptions.Web) ?? [];

    private static async Task NotifyAsync(IServiceProvider services, ApplicationDbContext context, PhotoCheck check,
        CancellationToken ct)
    {
        // Порівняння одне на все фото, тож пошкодженим може бути будь-який з інструментів на ньому: називаємо всі.
        var toolIds = check.Mismatch ? [new ToolId(check.ToolId)]
            : (await context.PhotoChecks.AsNoTracking()
                .Where(x => x.PhotoSessionId == check.PhotoSessionId && x.PreviousSessionId == check.PreviousSessionId)
                .Select(x => x.ToolId).Distinct().ToListAsync(ct)).Select(x => new ToolId(x)).ToList();
        var userId = new UserId(check.UserId);
        var names = (await context.Tools.AsNoTracking().Where(t => toolIds.Contains(t.Id))
            .Select(t => t.Nickname ?? t.Model!.Title + (t.SerialNumber == null ? "" : " " + t.SerialNumber))
            .ToListAsync(ct)).Order(StringComparer.CurrentCulture).ToList();
        var tool = names.Count == 0 ? "—"
            : string.Join(", ", names.Take(4)) + (names.Count > 4 ? $" +{names.Count - 4}" : "");
        var person = await context.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.FullName)
            .FirstOrDefaultAsync(ct) ?? "—";
        var finding = Findings(check.Findings).FirstOrDefault();
        var admins = await context.Users.AsNoTracking()
            .Where(u => u.IsActive && (u.Role!.Title == RoleNames.Admin || u.Role.Title == RoleNames.Owner))
            .Select(u => u.Id).ToListAsync(ct);
        foreach (var admin in admins)
        {
            var language = await services.GetRequiredService<IUserLanguage>().OfAsync(admin, ct);
            var detail = check.Mismatch ? check.SeenTool
                : NotificationTexts.IsEnglish(language) ? finding?.En : finding?.Uk;
            var (title, body) = NotificationTexts.PhotoCheck(language, check.Mismatch, check.Action, tool, person,
                detail is { Length: > 120 } ? detail[..120] : detail);
            if (body.Length > 500) body = body[..500];
            // Спільне фото кількох інструментів з одним пошкодженням — одне сповіщення.
            var subject = check.Mismatch ? $"{check.Id:N}" : check.PhotosHash![..32];
            await services.GetRequiredService<INotificationOutbox>().EnqueueAsync(admin, OutboxKinds.PhotoCheck,
                $"{OutboxKinds.PhotoCheck}:{subject}:{admin.Value:N}", check.Id, title, body, "/photo-checks", ct);
        }
    }

    // Доба ліміту — місцева, як і для розпізнавань.
    private DateTime StartOfToday(DateTime now) => StartOfDay(now, 0);
    private DateTime StartOfTomorrow(DateTime now) => StartOfDay(now, 1);

    private DateTime StartOfDay(DateTime now, int add)
    {
        var zone = NotificationTime.Resolve(notifications.TimeZone);
        var day = TimeZoneInfo.ConvertTimeFromUtc(now, zone).Date.AddDays(add);
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(day, DateTimeKind.Unspecified), zone);
    }
}
