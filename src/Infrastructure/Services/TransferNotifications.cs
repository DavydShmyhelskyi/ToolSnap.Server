using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Common.Localization;
using Domain.Models.Notifications;
using Domain.Models.ToolTransfers;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services;

public class TransferNotifications(
    ApplicationDbContext context,
    INotificationOutbox outbox,
    IUserLanguage languages,
    ILogger<TransferNotifications> logger) : ITransferNotifications
{
    private const string ToolRoute = "/transfers";
    private const string VehicleRoute = "/vehicles";

    private sealed record Transfer(UserId From, UserId To, bool Pending, bool Accepted, bool Rejected, string Subject);

    public Task ToolAsync(Guid transferId, CancellationToken cancellationToken) =>
        NotifyAsync(transferId, vehicle: false, cancellationToken);

    public Task VehicleAsync(Guid transferId, CancellationToken cancellationToken) =>
        NotifyAsync(transferId, vehicle: true, cancellationToken);

    public Task<bool> IsPendingAsync(Guid transferId, bool vehicle, CancellationToken cancellationToken)
    {
        // Без фільтра компанії: його перевірка потребує таблиць, до яких сервіс сповіщень прав не має.
        if (vehicle)
        {
            var id = new VehicleTransferId(transferId);
            return context.VehicleTransfers.IgnoreQueryFilters().AnyAsync(t => t.Id == id
                && t.Status == VehicleTransferStatus.Pending && t.Assignment!.ReturnedAt == null, cancellationToken);
        }

        var key = new ToolTransferId(transferId);
        return context.ToolTransfers.IgnoreQueryFilters().AnyAsync(t => t.Id == key
            && t.Status == ToolTransferStatus.Pending && t.ToolAssignment!.ReturnedAt == null, cancellationToken);
    }

    private async Task NotifyAsync(Guid transferId, bool vehicle, CancellationToken cancellationToken)
    {
        try
        {
            var transfer = vehicle
                ? await VehicleTransferAsync(transferId, cancellationToken)
                : await ToolTransferAsync(transferId, cancellationToken);
            if (transfer is null || !(transfer.Pending || transfer.Accepted || transfer.Rejected)) return;

            var recipient = transfer.Pending ? transfer.To : transfer.From;
            var other = transfer.Pending ? transfer.From : transfer.To;
            var name = await context.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(u => u.Id == other).Select(u => u.FullName).FirstOrDefaultAsync(cancellationToken) ?? "—";
            var english = NotificationTexts.IsEnglish(await languages.OfAsync(recipient, cancellationToken));

            var (title, body) = transfer.Pending
                ? NotificationTexts.TransferNew(english, vehicle, transfer.Subject, name)
                : NotificationTexts.TransferAnswer(english, transfer.Accepted, transfer.Subject, name);
            var kind = transfer.Pending
                ? vehicle ? OutboxKinds.VehicleTransferNew : OutboxKinds.ToolTransferNew
                : OutboxKinds.TransferAnswer;

            await outbox.EnqueueAsync(recipient, kind,
                $"{(vehicle ? "vtransfer" : "transfer")}:{transferId:N}:{(transfer.Pending ? "new" : "answer")}",
                transferId, title, body, vehicle ? VehicleRoute : ToolRoute, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Сповіщення про передачу {TransferId} не поставлено в чергу.", transferId);
        }
    }

    private async Task<Transfer?> ToolTransferAsync(Guid transferId, CancellationToken cancellationToken)
    {
        var id = new ToolTransferId(transferId);
        var row = await context.ToolTransfers.AsNoTracking().Where(t => t.Id == id)
            .Select(t => new
            {
                t.FromUserId,
                t.ToUserId,
                t.Status,
                Brand = t.ToolAssignment!.Tool!.Model!.Brand!.Title,
                Model = t.ToolAssignment.Tool.Model.Title,
                t.ToolAssignment.Tool.SerialNumber
            })
            .FirstOrDefaultAsync(cancellationToken);
        return row is null
            ? null
            : new Transfer(row.FromUserId, row.ToUserId,
                row.Status == ToolTransferStatus.Pending,
                row.Status == ToolTransferStatus.Accepted,
                row.Status == ToolTransferStatus.Rejected,
                Subject(row.Brand, row.Model, row.SerialNumber));
    }

    private async Task<Transfer?> VehicleTransferAsync(Guid transferId, CancellationToken cancellationToken)
    {
        var id = new VehicleTransferId(transferId);
        var row = await context.VehicleTransfers.AsNoTracking().Where(t => t.Id == id)
            .Select(t => new
            {
                t.FromUserId,
                t.ToUserId,
                t.Status,
                Brand = t.Assignment!.Vehicle!.Model!.Brand!.Title,
                Model = t.Assignment.Vehicle.Model.Title,
                t.Assignment.Vehicle.PlateNumber
            })
            .FirstOrDefaultAsync(cancellationToken);
        return row is null
            ? null
            : new Transfer(row.FromUserId, row.ToUserId,
                row.Status == VehicleTransferStatus.Pending,
                row.Status == VehicleTransferStatus.Accepted,
                row.Status == VehicleTransferStatus.Rejected,
                Subject(row.Brand, row.Model, row.PlateNumber));
    }

    private static string Subject(string brand, string model, string? number) =>
        string.IsNullOrWhiteSpace(number) ? $"{brand} {model}" : $"{brand} {model} ({number})";
}
