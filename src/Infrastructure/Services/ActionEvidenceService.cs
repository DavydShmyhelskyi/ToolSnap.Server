using System.Text.Json;
using Application.Common.Evidence;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Common.Settings;
using Domain.Models;
using Domain.Models.DetectedTools;
using Domain.Models.Detection;
using Domain.Models.Evidence;
using Domain.Models.Locations;
using Domain.Models.PhotoChecks;
using Domain.Models.PhotoSessions;
using Domain.Models.Tools;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services;

public class ActionEvidenceService(
    ApplicationDbContext context,
    IDetectionJobs jobs,
    IDetectionLimits limits,
    ICurrentTenant tenant,
    AttentionSettings settings,
    NotificationSettings notifications) : IActionEvidence
{
    public static readonly IReadOnlyList<string> VehicleSides = ["front", "back", "left", "right"];
    public const string DashboardKind = "dashboard";

    private static readonly IReadOnlyDictionary<string, string> KindNames = new Dictionary<string, string>
    {
        ["front"] = "спереду",
        ["back"] = "ззаду",
        ["left"] = "зліва",
        ["right"] = "справа",
        [DashboardKind] = "панель з пробігом чи мотогодинами"
    };

    public const string NoPhoto = "Додайте фото: без нього дію не приймаємо.";

    public async Task<string?> CheckPhotoAsync(ActionEvidenceInput input, Guid? photoSessionId,
        IReadOnlyList<string> requiredKinds, CancellationToken cancellationToken, PhotoReuse? reuse = null)
    {
        var session = photoSessionId is { } id
            ? await SessionAsync(id, cancellationToken)
            : null;
        var kinds = session is null
            ? []
            : await context.PhotosForDetection.AsNoTracking()
                .Where(p => p.PhotoSessionId == session.Id)
                .Select(p => p.Kind)
                .ToListAsync(cancellationToken);

        if (input.AllowWithoutPhoto)
            return null;
        if (session is null || kinds.Count == 0)
            return NoPhoto;
        if (session.UserId != input.ActorId)
            return "Ці фото зробив інший користувач.";
        if (session.UsedAt is not null && !await SameActionAsync(session.Id.Value, input, reuse, cancellationToken))
            return "Ці фото вже використані для іншої дії.";

        var missing = requiredKinds.Where(k => !kinds.Contains(k)).Select(k => KindNames.GetValueOrDefault(k, k)).ToList();
        return missing.Count == 0 ? null : $"Бракує фото: {string.Join(", ", missing)}.";
    }

    private async Task<bool> SameActionAsync(Guid sessionId, ActionEvidenceInput input, PhotoReuse? reuse,
        CancellationToken cancellationToken)
    {
        if (reuse is null)
            return false;
        var used = await context.ActionEvidence.AsNoTracking()
            .Where(x => x.PhotoSessionId == sessionId)
            .Select(x => new { x.SubjectType, x.SubjectId, x.Action, x.UserId, x.ClientAt })
            .ToListAsync(cancellationToken);
        var tool = new ToolId(reuse.ToolId);
        var subjects = used.Select(x => new Domain.Models.ToolAssignments.ToolAssignmentId(x.SubjectId)).ToList();
        var sameTool = await context.ToolAssignments
            .AnyAsync(a => subjects.Contains(a.Id) && a.ToolId == tool, cancellationToken);

        return used.Count > 0 && !sameTool && used.All(x =>
            x.SubjectType == AttentionSubjects.ToolAssignment && x.Action == reuse.Action
            && x.UserId == input.ActorId
            && (x.ClientAt is null || input.ClientAt is null
                || (x.ClientAt.Value - input.ClientAt.Value.ToUniversalTime()).Duration() < TimeSpan.FromMinutes(10)));
    }

    public async Task<IReadOnlyList<string>> VehiclePhotoKindsAsync(Guid vehicleId,
        CancellationToken cancellationToken)
    {
        // Компанія може задати свої обов'язкові сторони для категорії; типово — чотири й панель.
        var key = new VehicleId(vehicleId);
        var category = await context.Vehicles.AsNoTracking()
            .Where(v => v.Id == key)
            .Select(v => v.Model!.VehicleCategoryId)
            .FirstOrDefaultAsync(cancellationToken);
        if (category is not null)
        {
            var categoryId = category.Value;
            var rule = await context.VehiclePhotoRules.AsNoTracking()
                .FirstOrDefaultAsync(r => r.VehicleCategoryId == categoryId, cancellationToken);
            if (rule is not null)
                return rule.Sides.Split(',');
        }

        return await HasCounterAsync(vehicleId, cancellationToken) ? [.. VehicleSides, DashboardKind] : VehicleSides;
    }

    public async Task<string?> CheckVehicleAsync(ActionEvidenceInput input, Guid vehicleId,
        CancellationToken cancellationToken)
    {
        if (input.AllowWithoutPhoto)
            return null;
        if (input.Usage is < 0)
            return "Пробіг і мотогодини не можуть бути від'ємними.";
        return input.Usage is null && await HasCounterAsync(vehicleId, cancellationToken)
            ? "Введіть пробіг або мотогодини."
            : null;
    }

    public async Task RecordAsync(EvidenceRecord record, CancellationToken cancellationToken)
    {
        var input = record.Input;
        var session = record.PhotoSessionId is { } sessionId
            ? await SessionAsync(sessionId, cancellationToken)
            : null;
        var hasPhotos = session is not null && await context.PhotosForDetection
            .AnyAsync(p => p.PhotoSessionId == session.Id, cancellationToken);
        var fromPanel = input.AllowWithoutPhoto && !hasPhotos;
        // Неможливі координати (зокрема 1e999, нескінченність) — те саме, що їх немає.
        double? latitude = input.Latitude, longitude = input.Longitude;
        if (latitude is not (>= -90 and <= 90) || longitude is not (>= -180 and <= 180))
            (latitude, longitude) = (null, null);
        // Прямі маршрути передають місце лише у фотосесії; (0, 0) — «координат немає».
        if ((latitude is null || longitude is null) && session is not null
            && (session.Latitude != 0 || session.Longitude != 0))
            (latitude, longitude) = (session.Latitude, session.Longitude);

        var location = record.LocationId is { } locationId
            ? await context.Locations.AsNoTracking()
                .FirstOrDefaultAsync(l => l.Id == new LocationId(locationId), cancellationToken)
            : null;
        double? distance = latitude is { } lat && longitude is { } lon && location is not null
            ? Math.Round(Distance(lat, lon, location.Latitude, location.Longitude))
            : null;

        var tool = record.ToolId is { } toolId
            ? await context.Tools.AsNoTracking().FirstOrDefaultAsync(t => t.Id == new ToolId(toolId), cancellationToken)
            : null;

        await context.ActionEvidence.AddAsync(new ActionEvidence
        {
            SubjectType = record.SubjectType,
            SubjectId = record.SubjectId,
            Action = record.Action,
            UserId = input.ActorId,
            PhotoSessionId = session?.Id.Value,
            ClientAt = input.ClientAt?.ToUniversalTime(),
            Latitude = latitude,
            Longitude = longitude,
            DistanceMeters = distance,
            UsageValue = input.Usage,
            ChosenModelId = tool?.ModelId.Value,
            ChosenNickname = tool?.Nickname,
            DetectedToolId = record.DetectedToolId
        }, cancellationToken);

        var flags = new List<(string Code, string? Details)>();
        if (fromPanel)
        {
            flags.Add((AttentionCodes.FromPanel, null));
        }
        else
        {
            if (input.LowQuality) flags.Add((AttentionCodes.LowQuality, null));
            if (input.Manual) flags.Add((AttentionCodes.Manual, null));
            if (input.Mocked) flags.Add((AttentionCodes.MockLocation, null));
            if (latitude is null || longitude is null)
                flags.Add((AttentionCodes.NoLocation, null));
            else if (distance > settings.MaxDistanceMeters)
                flags.Add((AttentionCodes.FarFromLocation, distance.Value.ToString("0",
                    System.Globalization.CultureInfo.InvariantCulture)));
            if (input.ClientAt is { } clientAt
                && (DateTime.UtcNow - clientAt.ToUniversalTime()).Duration() > TimeSpan.FromHours(settings.TimeGapHours))
                flags.Add((AttentionCodes.TimeGap, null));
        }

        // Інструмент звіряємо з власним розпізнаванням; техніку Gemini не звіряє.
        if (tool is not null && hasPhotos)
        {
            var verdict = await VerifyAsync(session!, tool.ModelId.Value, tool.Nickname, record.DetectedToolId,
                input.ActorId, cancellationToken);
            if (verdict is { } found)
                flags.Add(found);
        }

        if (tool is not null && hasPhotos && !await context.PhotoChecks.AnyAsync(x => x.SubjectType == record.SubjectType
                && x.SubjectId == record.SubjectId && x.Action == record.Action, cancellationToken))
            await context.PhotoChecks.AddAsync(new PhotoCheck
            {
                SubjectType = record.SubjectType,
                SubjectId = record.SubjectId,
                Action = record.Action,
                ToolId = tool.Id.Value,
                UserId = input.ActorId,
                PhotoSessionId = session!.Id.Value,
                PreviousSessionId = await PreviousPhotosAsync(tool.Id, session.Id, cancellationToken)
            }, cancellationToken);

        foreach (var (code, details) in flags)
            await context.AttentionFlags.AddAsync(new AttentionFlag
            {
                SubjectType = record.SubjectType,
                SubjectId = record.SubjectId,
                Action = record.Action,
                Code = code,
                Severity = AttentionSeverities.Of(code),
                Details = details
            }, cancellationToken);

        if (session is not null)
            session.UsedAt ??= DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task FlagSelfApprovedAsync(string subjectType, Guid subjectId, CancellationToken cancellationToken)
    {
        context.AttentionFlags.Add(AttentionFlag.SelfApproved(subjectType, subjectId));
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AttentionItem>> FlagsAsync(bool onlyOpen, CancellationToken cancellationToken)
    {
        await ResolvePendingAsync(cancellationToken);

        var query = context.AttentionFlags.AsNoTracking();
        if (onlyOpen)
            query = query.Where(f => f.ReviewedAt == null && f.Code != AttentionCodes.VerifyPending);
        var flags = await query.OrderByDescending(f => f.CreatedAt).Take(1000).ToListAsync(cancellationToken);

        var reviewerIds = flags.Where(f => f.ReviewedByUserId != null)
            .Select(f => new UserId(f.ReviewedByUserId!.Value)).Distinct().ToList();
        var names = (await context.Users.AsNoTracking().Where(u => reviewerIds.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName }).ToListAsync(cancellationToken))
            .ToDictionary(u => u.Id.Value, u => u.FullName);

        return flags.Select(f => new AttentionItem(f,
            f.ReviewedByUserId is { } by ? names.GetValueOrDefault(by) : null)).ToList();
    }

    public async Task<IReadOnlyList<ActionEvidence>> EvidenceAsync(string subjectType, Guid subjectId,
        CancellationToken cancellationToken) =>
        await context.ActionEvidence.AsNoTracking()
            .Where(e => e.SubjectType == subjectType && e.SubjectId == subjectId)
            .OrderBy(e => e.ReceivedAt)
            .ToListAsync(cancellationToken);

    public async Task<bool> ReviewAsync(Guid flagId, Guid userId, string? comment,
        CancellationToken cancellationToken)
    {
        var flag = await context.AttentionFlags.FirstOrDefaultAsync(f => f.Id == flagId, cancellationToken);
        if (flag is null)
            return false;
        flag.Review(userId, comment);
        await context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<PhotoSession?> SessionAsync(Guid id, CancellationToken cancellationToken) =>
        await context.PhotoSessions.FirstOrDefaultAsync(s => s.Id == new PhotoSessionId(id), cancellationToken);

    private async Task<bool> HasCounterAsync(Guid vehicleId, CancellationToken cancellationToken)
    {
        var unit = await context.Vehicles.AsNoTracking()
            .Where(v => v.Id == new VehicleId(vehicleId))
            .Select(v => (VehicleUsageUnit?)v.Model!.Category!.UsageUnit)
            .FirstOrDefaultAsync(cancellationToken);
        return unit is not null and not VehicleUsageUnit.None;
    }

    /// <summary>
    /// Останні фото цього інструмента до теперішньої дії: видача, повернення або прийнята передача. Фото
    /// повернення порівнюється з видачею, фото видачі — з попереднім поверненням.
    /// </summary>
    private async Task<Guid?> PreviousPhotosAsync(ToolId toolId, PhotoSessionId current, CancellationToken cancellationToken)
    {
        var assignments = await context.ToolAssignments.AsNoTracking()
            .Where(a => a.ToolId == toolId && a.CancelledAt == null)
            .OrderByDescending(a => a.TakenAt).Take(5)
            .Select(a => new
            {
                a.TakenAt,
                Taken = a.TakenDetectedTool!.PhotoSessionId,
                a.ReturnedAt,
                Returned = a.ReturnedDetectedTool == null ? null : a.ReturnedDetectedTool.PhotoSessionId
            }).ToListAsync(cancellationToken);
        var transfers = (await context.ToolTransfers.AsNoTracking()
                .Where(t => t.ToolAssignment!.ToolId == toolId)
                .OrderByDescending(t => t.InitiatedAt).Take(5).Select(t => t.Id).ToListAsync(cancellationToken))
            .Select(t => t.Value).ToList();
        var accepted = await context.ActionEvidence.AsNoTracking()
            .Where(e => e.SubjectType == AttentionSubjects.ToolTransfer && transfers.Contains(e.SubjectId)
                        && e.PhotoSessionId != null)
            .Select(e => new { e.ReceivedAt, e.PhotoSessionId }).ToListAsync(cancellationToken);

        var sessions = assignments.Select(a => (At: a.TakenAt, Session: (Guid?)a.Taken.Value))
            .Concat(assignments.Where(a => a.ReturnedAt is not null)
                .Select(a => (At: a.ReturnedAt!.Value, Session: a.Returned?.Value)))
            .Concat(accepted.Select(a => (At: a.ReceivedAt, Session: a.PhotoSessionId)))
            .Where(x => x.Session is not null && x.Session != current.Value)
            .OrderByDescending(x => x.At).Select(x => x.Session!.Value).Distinct();
        foreach (var candidate in sessions)
        {
            var id = new PhotoSessionId(candidate);
            if (await context.PhotosForDetection.AnyAsync(p => p.PhotoSessionId == id, cancellationToken))
                return candidate;
        }

        return null;
    }

    // ---------------------------------------------------------------- звірка з Gemini

    public async Task<PhotoIdentity> IdentifyAsync(PhotoCheck check, CancellationToken cancellationToken)
    {
        var session = new PhotoSessionId(check.PhotoSessionId);
        var job = await jobs.GetBySessionAsync(session, cancellationToken);
        if (job is null || (job.CanRetryLater && check.WaitReason == PhotoCheckWaits.Unavailable))
        {
            var limit = await limits.EffectiveAsync(tenant.CompanyId, cancellationToken);
            var queued = job is null
                ? await jobs.AddWithinLimitAsync(
                    DetectionJob.NewVerification(new UserId(check.UserId), session, DateTime.UtcNow),
                    tenant.CompanyId, StartOfToday(), limit, cancellationToken) is not null
                : await jobs.RequeueWithinLimitAsync(job, tenant.CompanyId, StartOfToday(), limit, cancellationToken);
            await SetPendingFlagAsync(check, queued ? AttentionCodes.VerifyPending : AttentionCodes.NotVerified,
                cancellationToken);
            return new PhotoIdentity(queued ? PhotoIdentityState.Pending : PhotoIdentityState.Limit);
        }

        if (!job.IsFinished)
            return new PhotoIdentity(PhotoIdentityState.Pending);
        if (job.CanRetryLater)
        {
            await SetPendingFlagAsync(check, AttentionCodes.NotVerified, cancellationToken);
            return new PhotoIdentity(PhotoIdentityState.Unavailable);
        }

        var evidence = await context.ActionEvidence.AsNoTracking().FirstOrDefaultAsync(
            e => e.SubjectType == check.SubjectType && e.SubjectId == check.SubjectId && e.Action == check.Action
                 && e.ChosenModelId != null, cancellationToken);
        if (evidence is null)
            return new PhotoIdentity(PhotoIdentityState.Unknown);
        var verdict = await VerdictAsync(job, evidence, cancellationToken);
        foreach (var flag in await PendingFlagsAsync(check, cancellationToken))
            Apply(flag, verdict);
        await context.SaveChangesAsync(cancellationToken);
        return verdict switch
        {
            { Code: AttentionCodes.WrongTool or AttentionCodes.WrongModel } other
                => new PhotoIdentity(PhotoIdentityState.Other, other.Details),
            { Code: AttentionCodes.NotVerified } => new PhotoIdentity(PhotoIdentityState.Unknown),
            _ => new PhotoIdentity(PhotoIdentityState.Same)
        };
    }

    public async Task MarkNotVerifiedAsync(PhotoCheck check, bool notVerified, CancellationToken cancellationToken)
    {
        if (notVerified)
        {
            await SetPendingFlagAsync(check, AttentionCodes.NotVerified, cancellationToken);
            return;
        }

        context.AttentionFlags.RemoveRange(await PendingFlagsAsync(check, cancellationToken));
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Непереглянуті «звіряється» й «не перевірено» цієї дії.</summary>
    private async Task<List<AttentionFlag>> PendingFlagsAsync(PhotoCheck check, CancellationToken cancellationToken) =>
        await context.AttentionFlags.Where(f => f.SubjectType == check.SubjectType && f.SubjectId == check.SubjectId
            && f.Action == check.Action && f.ReviewedAt == null
            && (f.Code == AttentionCodes.VerifyPending || f.Code == AttentionCodes.NotVerified))
            .ToListAsync(cancellationToken);

    private async Task SetPendingFlagAsync(PhotoCheck check, string code, CancellationToken cancellationToken)
    {
        var flag = (await PendingFlagsAsync(check, cancellationToken)).FirstOrDefault();
        // Переглянуту позначку вдруге не ставимо: адміністратор про неї вже знає.
        if (flag is null && await context.AttentionFlags.AnyAsync(f => f.SubjectType == check.SubjectType
                && f.SubjectId == check.SubjectId && f.Action == check.Action && f.Code == code, cancellationToken))
            return;
        if (flag is null)
        {
            flag = new AttentionFlag
            {
                SubjectType = check.SubjectType,
                SubjectId = check.SubjectId,
                Action = check.Action,
                Code = code,
                Severity = AttentionSeverities.Of(code)
            };
            context.AttentionFlags.Add(flag);
        }

        flag.Code = code;
        flag.Severity = AttentionSeverities.Of(code);
        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task<(string Code, string? Details)?> VerdictAsync(DetectionJob job, ActionEvidence evidence,
        CancellationToken cancellationToken) => job.Status == DetectionJobStatuses.Succeeded
        ? await CompareAsync(job.Result, evidence.ChosenModelId!.Value, evidence.ChosenNickname,
            evidence.DetectedToolId, cancellationToken)
        : (AttentionCodes.NotVerified, null);

    private void Apply(AttentionFlag flag, (string Code, string? Details)? verdict)
    {
        if (verdict is not { } found)
        {
            context.AttentionFlags.Remove(flag);
            return;
        }

        flag.Code = found.Code;
        flag.Severity = AttentionSeverities.Of(found.Code);
        flag.Details = found.Details;
    }

    private record Candidate(string? ToolType, string? Brand, string? Model, float Confidence, string? Nickname = null);

    private record Envelope(List<Candidate>? Detections);

    private async Task<(string Code, string? Details)?> VerifyAsync(PhotoSession session, Guid modelId,
        string? nickname, Guid? detectedToolId, Guid actorId, CancellationToken cancellationToken)
    {
        var job = await jobs.GetBySessionAsync(session.Id, cancellationToken);
        if (job is null)
        {
            // Дія прийшла без розпізнавання (офлайн): ставимо в чергу в межах денного ліміту.
            var limit = await limits.EffectiveAsync(tenant.CompanyId, cancellationToken);
            var added = await jobs.AddWithinLimitAsync(
                DetectionJob.NewVerification(new UserId(actorId), session.Id, DateTime.UtcNow),
                tenant.CompanyId, StartOfToday(), limit, cancellationToken);
            return (added is null ? AttentionCodes.NotVerified : AttentionCodes.VerifyPending, null);
        }

        if (job.Status == DetectionJobStatuses.Succeeded)
            return await CompareAsync(job.Result, modelId, nickname, detectedToolId, cancellationToken);
        return job.IsFinished ? (AttentionCodes.NotVerified, null) : (AttentionCodes.VerifyPending, null);
    }

    private async Task ResolvePendingAsync(CancellationToken cancellationToken)
    {
        var pending = await context.AttentionFlags
            .Where(f => f.Code == AttentionCodes.VerifyPending && f.ReviewedAt == null)
            .Take(200).ToListAsync(cancellationToken);
        foreach (var flag in pending)
        {
            var evidence = await context.ActionEvidence.AsNoTracking().FirstOrDefaultAsync(
                e => e.SubjectType == flag.SubjectType && e.SubjectId == flag.SubjectId && e.Action == flag.Action
                     && e.PhotoSessionId != null && e.ChosenModelId != null, cancellationToken);
            if (evidence is null)
                continue;
            var job = await jobs.GetBySessionAsync(new PhotoSessionId(evidence.PhotoSessionId!.Value), cancellationToken);
            if (job is null || !job.IsFinished)
                continue;

            Apply(flag, await VerdictAsync(job, evidence, cancellationToken));
        }

        if (pending.Count > 0)
            await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary><c>null</c> — вибраний інструмент збігається з розпізнаним.</summary>
    private async Task<(string Code, string? Details)?> CompareAsync(string? resultJson, Guid modelId,
        string? nickname, Guid? detectedToolId, CancellationToken cancellationToken)
    {
        var candidates = resultJson is null
            ? []
            : JsonSerializer.Deserialize<Envelope>(resultJson, JsonSerializerOptions.Web)?.Detections ?? [];
        if (candidates.Count == 0)
            return (AttentionCodes.NotVerified, null);

        var chosen = await context.Models.AsNoTracking()
            .Where(m => m.Id == new Domain.Models.ToolInfo.ModelId(modelId))
            .Select(m => new { m.Title, m.IsGeneric, Type = m.ToolType!.Title, Brand = m.Brand!.Title })
            .FirstOrDefaultAsync(cancellationToken);
        if (chosen is null)
            return (AttentionCodes.NotVerified, null);

        static bool Same(string? a, string? b) =>
            string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
        bool TypeAndBrand(Candidate c) => Same(c.ToolType, chosen.Type)
            && (string.IsNullOrWhiteSpace(c.Brand) || chosen.Brand == SystemEntries.GenericBrand
                || Same(c.Brand, chosen.Brand));

        var exact = candidates.Where(c => TypeAndBrand(c) && Same(c.Model, chosen.Title))
            .OrderByDescending(c => Same(c.Nickname, nickname)).ThenByDescending(c => c.Confidence).FirstOrDefault();
        var best = exact ?? candidates.Where(TypeAndBrand).OrderByDescending(c => c.Confidence).FirstOrDefault()
            ?? candidates.OrderByDescending(c => c.Confidence).First();

        await StoreRecognizedAsync(detectedToolId, best, cancellationToken);

        // Тип, бренд і модель ті самі, а кличка на фото інша — жовта позначка.
        var otherNickname = !string.IsNullOrWhiteSpace(best.Nickname) && !Same(best.Nickname, nickname)
            ? (AttentionCodes.NicknameMismatch, (string?)best.Nickname)
            : ((string Code, string? Details)?)null;

        var recognized = string.Join(" ", new[] { best.ToolType, best.Brand, best.Model }
            .Where(x => !string.IsNullOrWhiteSpace(x)));
        if (!TypeAndBrand(best))
            return (AttentionCodes.WrongTool, recognized);
        // Конкретної моделі в обліку немає — звіряти нема з чим.
        if (chosen.IsGeneric)
            return otherNickname;

        var sure = best.Confidence >= settings.ConfidenceThreshold;
        if (exact is not null)
            return sure ? otherNickname : (AttentionCodes.UnsureModel, recognized);
        return sure && !string.IsNullOrWhiteSpace(best.Model)
            ? (AttentionCodes.WrongModel, recognized)
            : (AttentionCodes.UnsureModel, recognized);
    }

    /// <summary>У записі про інструмент вибране лишається моделлю, а розпізнане — текстом.</summary>
    private async Task StoreRecognizedAsync(Guid? detectedToolId, Candidate best, CancellationToken cancellationToken)
    {
        if (detectedToolId is not { } id)
            return;
        var row = await context.DetectedTools.FirstOrDefaultAsync(d => d.Id == new DetectedToolId(id), cancellationToken);
        if (row is null)
            return;
        var entry = context.Entry(row);
        entry.Property(d => d.TypeText).CurrentValue = best.ToolType;
        entry.Property(d => d.BrandText).CurrentValue = best.Brand;
        entry.Property(d => d.ModelText).CurrentValue = best.Model;
        entry.Property(d => d.Confidence).CurrentValue = best.Confidence;
    }

    private DateTime StartOfToday()
    {
        var zone = NotificationTime.Resolve(notifications.TimeZone);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone);
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localNow.Date, DateTimeKind.Unspecified), zone);
    }

    private static double Distance(double lat1, double lon1, double lat2, double lon2)
    {
        static double Rad(double deg) => deg * Math.PI / 180;
        var a = Math.Pow(Math.Sin(Rad(lat2 - lat1) / 2), 2)
                + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Pow(Math.Sin(Rad(lon2 - lon1) / 2), 2);
        return 6371000 * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }
}
