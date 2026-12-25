using Application.Common.Behaviours;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Common.Localization;
using Domain.Models.Notifications;
using Domain.Models.Damage;
using Domain.Models.Evidence;
using Domain.Models.PhotoSessions;
using Domain.Models.Roles;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolLiabilities;
using Domain.Models.Tools;
using Domain.Models.ToolTransfers;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services;

public class DamageReportService(
    ApplicationDbContext context, INotificationOutbox outbox, IUserLanguage languages) : IDamageReports
{
    public async Task<(DamageReport? Report, string? Refusal)> CreateAsync(
        Guid actorId, bool privileged, NewDamageReport input, CancellationToken cancellationToken)
    {
        // Репорт міняє борг за видачею, а його тим часом могла б закрити прийнята передача.
        using var transaction = await context.BeginTransactionAsync(cancellationToken);
        await context.LockAsync(CompanyLock.Name(context.CurrentCompanyId), cancellationToken);
        var result = await CreateLockedAsync(actorId, privileged, input, cancellationToken);
        transaction.Commit();
        return result;
    }

    private async Task<(DamageReport? Report, string? Refusal)> CreateLockedAsync(
        Guid actorId, bool privileged, NewDamageReport input, CancellationToken cancellationToken)
    {
        if (input.ToolId is null == input.VehicleId is null)
            return (null, "Вкажіть інструмент або техніку.");
        if (!DamageStages.All.Contains(input.Stage)) return (null, "Невідомий етап репорту.");
        if (!DamageSeverities.All.Contains(input.Severity)) return (null, "Вкажіть критичність.");
        if (string.IsNullOrWhiteSpace(input.Description) || input.Description.Length > 2000)
            return (null, "Опишіть пошкодження.");
        var type = input.VehicleId is null ? DamageTypes.ToolDamage : input.Type ?? "other";
        if (input.VehicleId is not null && !DamageTypes.Vehicle.Contains(type))
            return (null, "Невідомий тип репорту.");

        // Фото обов'язкові: сесія своєї компанії, зроблена тим, хто подає (адміністратор — без обмеження).
        PhotoSession? session = null;
        if (input.PhotoSessionId is { } sessionId)
        {
            var id = new PhotoSessionId(sessionId);
            session = await context.PhotoSessions.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
        }

        var hasPhotos = session is not null && await context.PhotosForDetection
            .AnyAsync(p => p.PhotoSessionId == session.Id, cancellationToken);
        if (!privileged && (!hasPhotos || session!.UserId != actorId))
            return (null, "Додайте фото пошкодження з камери.");

        Guid? assignmentId;
        Guid? responsible;
        if (input.ToolId is { } toolId)
        {
            var id = new ToolId(toolId);
            if (!await context.Tools.AnyAsync(t => t.Id == id, cancellationToken))
                return (null, "Інструмент не знайдено.");
            (assignmentId, responsible) = await ToolResponsibleAsync(id, actorId, input.Stage, cancellationToken);
        }
        else
        {
            var id = new VehicleId(input.VehicleId!.Value);
            if (!await context.Vehicles.AnyAsync(v => v.Id == id, cancellationToken))
                return (null, "Техніку не знайдено.");
            (assignmentId, responsible) = await VehicleResponsibleAsync(id, actorId, input.Stage, cancellationToken);
        }

        if (input.Stage == DamageStages.Card && !privileged && responsible != actorId)
            return (null, "Це не числиться за вами.");

        var report = new DamageReport
        {
            ToolId = input.ToolId,
            VehicleId = input.VehicleId,
            AssignmentId = assignmentId,
            ResponsibleUserId = responsible,
            ReportedByUserId = actorId,
            Stage = input.Stage,
            Type = type,
            Severity = input.Severity,
            Description = input.Description.Trim(),
            Place = string.IsNullOrWhiteSpace(input.Place) ? null : input.Place.Trim(),
            Usage = input.Usage,
            OccurredAt = input.OccurredAt?.ToUniversalTime() ?? DateTime.UtcNow,
            PhotoSessionId = session?.Id.Value
        };
        context.DamageReports.Add(report);
        if (session is not null) session.UsedAt ??= DateTime.UtcNow;

        // Невирішений репорт тримає відповідальність за тим, на кому зламалося: передача її не закриє.
        if (report.ToolId is not null && assignmentId is { } aid && responsible is { } user)
        {
            var assignment = new ToolAssignmentId(aid);
            var owner = new UserId(user);
            var open = await context.ToolLiabilities.FirstOrDefaultAsync(
                l => l.ToolAssignmentId == assignment && l.UserId == owner && l.ClosedAt == null
                     && (l.Status == ToolLiabilityStatus.Open || l.Status == ToolLiabilityStatus.DamageReported),
                cancellationToken);
            if (open is { Status: ToolLiabilityStatus.Open }) open.ReportDamage(Note(report.Description));
            // За цим записом рішення впізнає саме це пошкодження, навіть коли борг уже підтвердили в «Боргах».
            report.LiabilityId = open?.Id.Value;
        }

        await context.SaveChangesAsync(cancellationToken);
        // ДТП і «не працює» (інструмент чи техніка) не чекають, доки адміністратор сам зазирне.
        if (report.Type == DamageTypes.Accident || report.Severity == DamageSeverities.Broken)
            await NotifyAdminsAsync(report, cancellationToken);
        return (report, null);
    }

    public async Task<(DamageReport? Report, string? Refusal)> DecideAsync(
        Guid id, Guid adminId, DamageDecision decision, CancellationToken cancellationToken)
    {
        // Два натискання поспіль не мають записати два борги.
        using var transaction = await context.BeginTransactionAsync(cancellationToken);
        await context.LockAsync(CompanyLock.Name(context.CurrentCompanyId), cancellationToken);
        var result = await DecideLockedAsync(id, adminId, decision, cancellationToken);
        transaction.Commit();
        return result;
    }

    private async Task<(DamageReport? Report, string? Refusal)> DecideLockedAsync(
        Guid id, Guid adminId, DamageDecision decision, CancellationToken cancellationToken)
    {
        var report = await context.DamageReports.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (report is null) return (null, null);
        if (!DamageStatuses.All.Contains(decision.Status)) return (null, "Невідомий статус.");
        if (decision.Payer is not null && !DamagePayers.All.Contains(decision.Payer))
            return (null, "Невідомий платник.");
        if (decision.RepairCost is < 0) return (null, "Вартість ремонту не може бути від'ємною.");

        if (decision.MaintenanceId is { } maintenance)
        {
            var maintenanceId = new VehicleMaintenanceId(maintenance);
            var vehicleId = new VehicleId(report.VehicleId ?? Guid.Empty);
            if (!await context.VehicleMaintenance.AnyAsync(
                    m => m.Id == maintenanceId && m.VehicleId == vehicleId, cancellationToken))
                return (null, "Запис обслуговування не знайдено.");
        }

        var rejected = decision.Status == DamageStatuses.Rejected;
        var liability = report.DecidedAt is null ? await LiabilityOfAsync(report, cancellationToken) : null;
        // Закрили, не вказавши платника, — отже, працівник не платить: інакше борг завис би на ньому. Але якщо борг за це
        // пошкодження вже підтвердили в «Боргах», платника визначено там.
        var confirmed = liability is { Status: ToolLiabilityStatus.Damaged or ToolLiabilityStatus.Compensated };
        var newPayer = rejected ? null
            : decision.Payer ?? (decision.Status == DamageStatuses.Closed && report.DecidedAt is null
                ? confirmed ? DamagePayers.Worker : DamagePayers.Company : null);
        var amount = decision.Amount ?? (decision.Payer is null && confirmed ? liability!.CompensationAmount : null);
        if (report.DecidedAt is not null && newPayer is not null && newPayer != report.Payer)
            return (null, "Рішення про оплату вже ухвалене; борг змінюється в матеріальній відповідальності.");
        if (rejected && report.DecidedAt is not null && report.LiabilityId is { } liabilityId)
        {
            var debtId = new ToolLiabilityId(liabilityId);
            // «Відхилено» обіцяє працівникові, що боргу немає, а він лишився б.
            if (report.Payer == DamagePayers.Worker && await context.ToolLiabilities.AnyAsync(
                    l => l.Id == debtId && l.ClosedAt == null && l.Status == ToolLiabilityStatus.Damaged, cancellationToken))
                return (null, "Рішення про оплату вже ухвалене; борг змінюється в матеріальній відповідальності.");
        }

        var decidesNow = report.DecidedAt is null && (newPayer is not null || rejected);
        if (decidesNow && newPayer == DamagePayers.Worker)
        {
            if (amount is not > 0) return (null, "Впишіть суму, яку має сплатити працівник.");
            if (report.ResponsibleUserId is null) return (null, "Немає працівника, на якого записати борг.");
            // Повна ціна втраченого вже охоплює пошкодження.
            if (report.LiabilityId is { } linkedId)
            {
                var recordId = new ToolLiabilityId(linkedId);
                if (await context.ToolLiabilities.AnyAsync(
                        l => l.Id == recordId && l.ClosedAt == null && l.Status == ToolLiabilityStatus.Lost, cancellationToken))
                    return (null, "Рішення про оплату вже ухвалене; борг змінюється в матеріальній відповідальності.");
            }
        }

        report.Status = decision.Status;
        report.RepairCost = decision.RepairCost ?? report.RepairCost;
        report.DecisionNote = decision.Note?.Trim() ?? report.DecisionNote;
        report.MaintenanceId = decision.MaintenanceId ?? report.MaintenanceId;
        if (decision.Paid && report.Payer == DamagePayers.Worker) report.PaidAt ??= DateTime.UtcNow;

        // Борг за техніку живе в самому репорті: суму виправляють тут, доки його не сплачено.
        if (!decidesNow && report is { ToolId: null, Payer: DamagePayers.Worker, PaidAt: null }
            && decision is { Payer: DamagePayers.Worker, Amount: { } corrected })
        {
            if (corrected <= 0) return (null, "Впишіть суму, яку має сплатити працівник.");
            report.Amount = corrected;
            if (report.ResponsibleUserId == adminId && !await context.AttentionFlags.AnyAsync(f =>
                    f.SubjectType == AttentionSubjects.DamageReport && f.SubjectId == report.Id
                    && f.Code == AttentionCodes.SelfApproved && f.ReviewedAt == null, cancellationToken))
                context.AttentionFlags.Add(AttentionFlag.SelfApproved(AttentionSubjects.DamageReport, report.Id));
        }

        if (decidesNow)
        {
            report.Payer = newPayer;
            report.Amount = newPayer == DamagePayers.Worker ? amount : null;
            report.DecidedAt = DateTime.UtcNow;
            report.DecidedByUserId = adminId;
            if (report.ReportedByUserId == adminId || report.ResponsibleUserId == adminId)
                context.AttentionFlags.Add(AttentionFlag.SelfApproved(AttentionSubjects.DamageReport, report.Id));
            if (report.ToolId is not null)
                await ApplyToLiabilityAsync(report, liability, cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
        if (decidesNow && report.ResponsibleUserId is { } worker)
            await NotifyWorkerAsync(report, worker, rejected, cancellationToken);
        return (report, null);
    }

    /// <summary>
    /// Запис відповідальності, який веде саме це пошкодження. Інші борги тієї ж видачі (доданий вручну чи за іншим репортом)
    /// рішення не змінює.
    /// </summary>
    private async Task<ToolLiability?> LiabilityOfAsync(DamageReport report, CancellationToken cancellationToken)
    {
        if (report.ToolId is null || report.AssignmentId is not { } aid || report.ResponsibleUserId is not { } user) return null;
        var assignmentId = new ToolAssignmentId(aid);
        var userId = new UserId(user);
        var all = await context.ToolLiabilities.Include(l => l.Claims)
            .Where(l => l.ToolAssignmentId == assignmentId && l.UserId == userId).ToListAsync(cancellationToken);
        var linked = all.FirstOrDefault(l => l.Id.Value == report.LiabilityId);
        if (linked is { Status: ToolLiabilityStatus.Damaged or ToolLiabilityStatus.Compensated }
            // Спільне повідомлення двох репортів міг уже забрати інший: тоді це борг за інше пошкодження.
            && !await context.DamageReports.AnyAsync(r => r.Id != report.Id && r.LiabilityId == report.LiabilityId
                && r.Payer == DamagePayers.Worker, cancellationToken))
            return linked;

        // Спершу власне повідомлення; репорт без посилання бере те, що чекає на рішення.
        var waiting = all.Where(l => l is { ClosedAt: null, Status: ToolLiabilityStatus.DamageReported }).ToList();
        return waiting.FirstOrDefault(l => l == linked) ?? waiting.FirstOrDefault();
    }

    private async Task ApplyToLiabilityAsync(
        DamageReport report, ToolLiability? liability, CancellationToken cancellationToken)
    {
        if (report.AssignmentId is not { } aid || report.ResponsibleUserId is not { } user) return;
        var assignmentId = new ToolAssignmentId(aid);
        var userId = new UserId(user);

        if (report.Payer == DamagePayers.Worker)
        {
            switch (liability?.Status)
            {
                case ToolLiabilityStatus.DamageReported:
                    liability.MarkDamaged(report.Amount, Note(report.Description));
                    report.LiabilityId = liability.Id.Value;
                    return;
                case ToolLiabilityStatus.Damaged when liability.ClosedAt is null:
                    liability.Edit(report.Amount!.Value, liability.Note);
                    return;
                case ToolLiabilityStatus.Compensated:
                    // За це пошкодження вже сплачено: вдруге не нараховуємо.
                    report.PaidAt ??= liability.ClosedAt;
                    return;
            }

            var toolId = new ToolId(report.ToolId!.Value);
            var price = await context.Tools.Where(t => t.Id == toolId)
                .Select(t => t.Price).FirstOrDefaultAsync(cancellationToken);
            var debt = ToolLiability.NewDebt(assignmentId, userId, price, ToolLiabilityStatus.Damaged,
                report.Amount, Note(report.Description));
            context.ToolLiabilities.Add(debt);
            report.LiabilityId = debt.Id.Value;
            return;
        }

        if (liability is not { ClosedAt: null, Status: ToolLiabilityStatus.DamageReported or ToolLiabilityStatus.Damaged })
            return;
        // Працівник уже надіслав квитанцію: спершу її розглядають у «Боргах».
        if (liability.PendingClaim is not null) return;
        var others = await context.DamageReports.AnyAsync(r => r.Id != report.Id && r.AssignmentId == aid
            && r.ResponsibleUserId == user && r.DecidedAt == null, cancellationToken);
        if (others) return;

        var assignment = await context.ToolAssignments
            .FirstOrDefaultAsync(a => a.Id == assignmentId, cancellationToken);
        // Інструмент сходив до іншого й повернувся: відкритий запис уже є, другого база не прийме.
        var hasOpen = await context.ToolLiabilities.AnyAsync(l => l.ToolAssignmentId == assignmentId
            && l.ClosedAt == null && l.Status == ToolLiabilityStatus.Open, cancellationToken);
        if (assignment is { ReturnedAt: null } && assignment.UserId == userId && !hasOpen)
        {
            liability.RevertToOpen();
            await DamageReportLinks.ReleaseAsync(context, liability.Id, cancellationToken);
        }
        else
            liability.RejectDamage(report.DecisionNote);

        // Інструмент ходив туди й назад, тож повідомлень кілька, а репортів без рішення вже немає: чекати нічого.
        foreach (var rest in await context.ToolLiabilities.Include(l => l.Claims)
                     .Where(l => l.ToolAssignmentId == assignmentId && l.UserId == userId && l.Id != liability.Id
                                 && l.ClosedAt == null && l.Status == ToolLiabilityStatus.DamageReported)
                     .ToListAsync(cancellationToken))
            if (rest.PendingClaim is null)
                rest.RejectDamage(report.DecisionNote);
    }

    private async Task<(Guid? Assignment, Guid? User)> ToolResponsibleAsync(
        ToolId tool, Guid actorId, string stage, CancellationToken cancellationToken)
    {
        var history = context.ToolAssignments.AsNoTracking().Where(a => a.ToolId == tool && a.CancelledAt == null);
        var actor = new UserId(actorId);
        // Репорт при прийнятті телефон надсилає ще до самого прийняття, тож запит може очікувати.
        if (stage == DamageStages.Accept)
        {
            var transfer = await context.ToolTransfers.AsNoTracking()
                .Where(t => t.ToolAssignment!.ToolId == tool && t.ToUserId == actor
                            && (t.Status == ToolTransferStatus.Pending || t.Status == ToolTransferStatus.Accepted))
                .OrderByDescending(t => t.InitiatedAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (transfer is not null) return (transfer.ToolAssignmentId.Value, transfer.FromUserId.Value);
        }

        if (stage == DamageStages.Take)
        {
            // Зламано до взяття: той, хто тримав останнім (щойно оформлена видача не рахується).
            var previous = await history.Where(a => a.ReturnedAt != null)
                .OrderByDescending(a => a.TakenAt).FirstOrDefaultAsync(cancellationToken);
            return (previous?.Id.Value, previous?.UserId.Value);
        }

        var active = await history.FirstOrDefaultAsync(a => a.ReturnedAt == null, cancellationToken);
        if (stage == DamageStages.Card && active is not null) return (active.Id.Value, active.UserId.Value);
        var own = await history.Where(a => a.UserId == actor)
            .OrderByDescending(a => a.TakenAt).FirstOrDefaultAsync(cancellationToken);
        return (own?.Id.Value, own?.UserId.Value);
    }

    private async Task<(Guid? Assignment, Guid? User)> VehicleResponsibleAsync(
        VehicleId vehicle, Guid actorId, string stage, CancellationToken cancellationToken)
    {
        var history = context.VehicleAssignments.AsNoTracking().Where(a => a.VehicleId == vehicle);
        var actor = new UserId(actorId);
        if (stage == DamageStages.Accept)
        {
            var transfer = await context.VehicleTransfers.AsNoTracking()
                .Where(t => t.Assignment!.VehicleId == vehicle && t.ToUserId == actor
                            && (t.Status == VehicleTransferStatus.Pending || t.Status == VehicleTransferStatus.Accepted))
                .OrderByDescending(t => t.InitiatedAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (transfer is not null) return (transfer.VehicleAssignmentId.Value, transfer.FromUserId.Value);
        }

        if (stage == DamageStages.Take)
        {
            var previous = await history.Where(a => a.ReturnedAt != null)
                .OrderByDescending(a => a.TakenAt).FirstOrDefaultAsync(cancellationToken);
            return (previous?.Id.Value, previous?.UserId.Value);
        }

        var active = await history.FirstOrDefaultAsync(a => a.ReturnedAt == null, cancellationToken);
        if (stage == DamageStages.Card && active is not null) return (active.Id.Value, active.UserId.Value);
        var own = await history.Where(a => a.UserId == actor)
            .OrderByDescending(a => a.TakenAt).FirstOrDefaultAsync(cancellationToken);
        return (own?.Id.Value, own?.UserId.Value);
    }

    public Task<bool> IsDecidedAsync(Guid toolAssignmentId, CancellationToken cancellationToken) =>
        context.DamageReports.AnyAsync(r => r.AssignmentId == toolAssignmentId && r.DecidedAt != null, cancellationToken);

    public async Task<bool> AcknowledgeAsync(Guid reportId, Guid userId, CancellationToken cancellationToken)
    {
        if (!await context.DamageReports.AnyAsync(r => r.Id == reportId, cancellationToken)) return false;
        if (!await context.DamageAcknowledgements.AnyAsync(a => a.ReportId == reportId && a.UserId == userId,
                cancellationToken))
        {
            context.DamageAcknowledgements.Add(new DamageAcknowledgement { ReportId = reportId, UserId = userId });
            await context.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    public async Task<IReadOnlyList<DamageReport>> ListAsync(
        Guid actorId, bool privileged, CancellationToken cancellationToken)
    {
        var query = context.DamageReports.AsNoTracking();
        if (!privileged)
            query = query.Where(r => r.ReportedByUserId == actorId || r.ResponsibleUserId == actorId);
        return await query.OrderByDescending(r => r.ReportedAt).Take(1000).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DamageReport>> OpenAsync(CancellationToken cancellationToken) =>
        await context.DamageReports.AsNoTracking()
            .Where(r => r.Status == DamageStatuses.New || r.Status == DamageStatuses.Checking
                        || r.Status == DamageStatuses.Repair)
            .OrderByDescending(r => r.ReportedAt).Take(500).ToListAsync(cancellationToken);

    public async Task<DamageReportDetails?> DetailsAsync(Guid id, CancellationToken cancellationToken)
    {
        var report = await context.DamageReports.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (report is null) return null;

        decimal? price = null;
        DateTime? created = null;
        IReadOnlyList<DamageChainLink> chain = [];
        if (report.ToolId is { } toolId)
        {
            var key = new ToolId(toolId);
            var tool = await context.Tools.AsNoTracking().FirstOrDefaultAsync(t => t.Id == key, cancellationToken);
            (price, created) = (tool?.Price, tool?.CreatedAt);
            chain = await HoldersAsync(toolId, 100, cancellationToken);
        }
        else if (report.VehicleId is { } vehicleId)
        {
            var key = new VehicleId(vehicleId);
            var vehicle = await context.Vehicles.AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == key, cancellationToken);
            (price, created) = (vehicle?.Price, vehicle?.CreatedAt);
            var assignments = await context.VehicleAssignments.AsNoTracking()
                .Where(a => a.VehicleId == key)
                .OrderByDescending(a => a.TakenAt).Take(100).ToListAsync(cancellationToken);
            chain = await LinksAsync(
                assignments.Select(a => (a.Id.Value, a.UserId.Value, a.TakenAt, a.ReturnedAt)).ToList(),
                cancellationToken);
        }

        var held = Math.Round(chain.Sum(c => ((c.ReturnedAt ?? DateTime.UtcNow) - c.TakenAt).TotalHours), 1);
        var names = await NamesAsync(
            new[] { report.ResponsibleUserId, report.ReportedByUserId }.OfType<Guid>().ToList(), cancellationToken);
        var acknowledged = await context.DamageAcknowledgements.AsNoTracking()
            .Where(a => a.ReportId == id).Select(a => a.UserId).ToListAsync(cancellationToken);
        return new DamageReportDetails(report,
            report.ResponsibleUserId is { } r ? names.GetValueOrDefault(r) : null,
            names.GetValueOrDefault(report.ReportedByUserId), price, created, held, chain, acknowledged);
    }

    public async Task<IReadOnlyList<DamageChainLink>> HoldersAsync(
        Guid toolId, int take, CancellationToken cancellationToken)
    {
        var key = new ToolId(toolId);
        var assignments = await context.ToolAssignments.AsNoTracking()
            .Where(a => a.ToolId == key && a.CancelledAt == null)
            .OrderByDescending(a => a.TakenAt).Take(take).ToListAsync(cancellationToken);
        return await LinksAsync(
            assignments.Select(a => (a.Id.Value, a.UserId.Value, a.TakenAt, a.ReturnedAt)).ToList(),
            cancellationToken);
    }

    private async Task<IReadOnlyList<DamageChainLink>> LinksAsync(
        List<(Guid Id, Guid User, DateTime Taken, DateTime? Returned)> rows, CancellationToken cancellationToken)
    {
        var ids = rows.Select(r => r.Id).ToList();
        var photos = await context.ActionEvidence.AsNoTracking()
            .Where(e => ids.Contains(e.SubjectId) && e.PhotoSessionId != null)
            .Select(e => new { e.SubjectId, e.Action, e.PhotoSessionId })
            .ToListAsync(cancellationToken);
        var names = await NamesAsync(rows.Select(r => r.User).Distinct().ToList(), cancellationToken);
        Guid? Photo(Guid id, string action) =>
            photos.FirstOrDefault(p => p.SubjectId == id && p.Action == action)?.PhotoSessionId;

        return rows.Select(r => new DamageChainLink(r.Id, r.User, names.GetValueOrDefault(r.User), r.Taken, r.Returned,
            Photo(r.Id, "take"), Photo(r.Id, "return"))).ToList();
    }

    private async Task<Dictionary<Guid, string>> NamesAsync(List<Guid> ids, CancellationToken cancellationToken)
    {
        var keys = ids.Select(i => new UserId(i)).ToList();
        return (await context.Users.AsNoTracking().Where(u => keys.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName }).ToListAsync(cancellationToken))
            .ToDictionary(u => u.Id.Value, u => u.FullName);
    }

    private async Task NotifyAdminsAsync(DamageReport report, CancellationToken cancellationToken)
    {
        var admins = await context.Users.AsNoTracking()
            .Where(u => u.IsActive && (u.Role!.Title == RoleNames.Admin || u.Role.Title == RoleNames.Owner))
            .Select(u => u.Id).ToListAsync(cancellationToken);
        var accident = report.Type == DamageTypes.Accident;
        var kind = accident ? "accident" : OutboxKinds.CriticalDamage;
        foreach (var admin in admins)
        {
            var language = await languages.OfAsync(admin, cancellationToken);
            await outbox.EnqueueAsync(admin, kind, $"{kind}:{report.Id}:{admin.Value}", report.Id,
                accident
                    ? NotificationTexts.IsEnglish(language) ? "Road accident" : "ДТП"
                    : NotificationTexts.CriticalDamageTitle(language, report.VehicleId is not null),
                report.Description.Length > 120 ? report.Description[..120] : report.Description,
                "/notifications", cancellationToken);
        }
    }

    private async Task NotifyWorkerAsync(
        DamageReport report, Guid worker, bool rejected, CancellationToken cancellationToken)
    {
        var user = new UserId(worker);
        var english = await languages.OfAsync(user, cancellationToken) == "en";
        var title = rejected
            ? english ? "Damage report rejected" : "Репорт про пошкодження відхилено"
            : english ? "Damage report confirmed" : "Репорт про пошкодження підтверджено";
        var body = report.Payer == DamagePayers.Worker
            ? english ? $"To pay: {report.Amount:0.00}" : $"До сплати: {report.Amount:0.00} грн"
            : english ? "You have nothing to pay." : "Вам нічого сплачувати не треба.";
        await outbox.EnqueueAsync(user, "damage_decision", $"damage:{report.Id}", report.Id, title, body,
            "/liability", cancellationToken);
    }

    private static string Note(string text) => text.Length > 1000 ? text[..1000] : text;
}
