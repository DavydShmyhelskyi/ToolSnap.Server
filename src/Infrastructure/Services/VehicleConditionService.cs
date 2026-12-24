using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Common.Localization;
using Domain.Models;
using Domain.Models.Damage;
using Domain.Models.Evidence;
using Domain.Models.Notifications;
using Domain.Models.Roles;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services;

public class VehicleConditionService(
    ApplicationDbContext context, INotificationOutbox outbox, IUserLanguage languages) : IVehicleCondition
{
    public async Task<VehicleCondition?> OfAsync(Guid vehicleId, CancellationToken cancellationToken)
    {
        var id = new VehicleId(vehicleId);
        var status = await context.Vehicles.AsNoTracking().Where(v => v.Id == id)
            .Select(v => v.Status!.Title).FirstOrDefaultAsync(cancellationToken);
        if (SystemEntries.VehicleMarkCode(status) is not { } mark)
            return null;

        // Примітки ТО бачить лише адміністрація (там бувають ціни й підрядники), тому причина — з репорту.
        var reason = await context.DamageReports.AsNoTracking()
            .Where(r => r.VehicleId == vehicleId && (r.Status == DamageStatuses.New
                || r.Status == DamageStatuses.Checking || r.Status == DamageStatuses.Repair))
            .OrderByDescending(r => r.ReportedAt)
            .Select(r => r.Description).FirstOrDefaultAsync(cancellationToken);
        return new VehicleCondition(mark, reason);
    }

    public async Task ReportTakenAsync(Guid vehicleId, VehicleCondition condition, Guid takerId, string subjectType,
        Guid subjectId, string action, CancellationToken cancellationToken)
    {
        var repair = condition.Mark == SystemEntries.VehicleInRepair;
        var code = repair ? AttentionCodes.VehicleInRepair : AttentionCodes.VehicleInService;
        context.AttentionFlags.Add(new AttentionFlag
        {
            SubjectType = subjectType,
            SubjectId = subjectId,
            Action = action,
            Code = code,
            Severity = AttentionSeverities.Of(code),
            Details = Short(condition.Reason, 200)
        });
        await context.SaveChangesAsync(cancellationToken);

        var id = new VehicleId(vehicleId);
        var plate = await context.Vehicles.AsNoTracking().Where(v => v.Id == id)
            .Select(v => v.PlateNumber ?? v.Vin).FirstOrDefaultAsync(cancellationToken) ?? "—";
        var taker = new UserId(takerId);
        var name = await context.Users.AsNoTracking().Where(u => u.Id == taker)
            .Select(u => u.FullName).FirstOrDefaultAsync(cancellationToken) ?? "—";
        var admins = await context.Users.AsNoTracking()
            .Where(u => u.IsActive && u.Id != taker
                        && (u.Role!.Title == RoleNames.Admin || u.Role.Title == RoleNames.Owner))
            .Select(u => u.Id).ToListAsync(cancellationToken);
        foreach (var admin in admins)
        {
            var (title, body) = NotificationTexts.VehicleTakenOutOfService(
                await languages.OfAsync(admin, cancellationToken), repair, plate, name, Short(condition.Reason, 100));
            await outbox.EnqueueAsync(admin, OutboxKinds.VehicleCondition,
                $"{OutboxKinds.VehicleCondition}:{subjectId:N}:{admin.Value:N}", subjectId, title, body,
                "/notifications", cancellationToken);
        }
    }

    private static string? Short(string? text, int length) =>
        text is null || text.Length <= length ? text : text[..length];
}
