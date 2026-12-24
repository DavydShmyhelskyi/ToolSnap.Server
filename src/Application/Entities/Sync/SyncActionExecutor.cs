using Application.Common.Availability;
using Application.Common.Evidence;
using Application.Common.Localization;
using Application.Common.Persistence;
using Application.Common.Interfaces.Services;
using Application.Common.Exceptions;
using Application.Common.Interfaces.Queries;
using Application.Entities.Rentals.Commands;
using Application.Entities.WorkReports.Commands;
using Application.Entities.WorkShifts.Commands;
using Application.Common.Interfaces.Repositories;
using Application.Entities.FuelLogs.Commands;
using Application.Entities.PhotoForDetections.Commands;
using Application.Entities.PhotoSessions.Commands;
using Application.Entities.ToolAssignments.Commands;
using Application.Entities.ToolLiabilities.Commands;
using Application.Entities.ToolTransfers.Commands;
using Application.Entities.VehicleAssignments.Commands;
using Application.Entities.VehicleTransfers.Commands;
using Domain.Models.DetectedTools;
using Domain.Models.Locations;
using Domain.Models.PhotoSessions;
using Domain.Models.Sync;
using Domain.Models.ToolLiabilities;
using Domain.Models.Tools;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using LanguageExt;
using MediatR;

namespace Application.Entities.Sync;

public record SyncOutcome(
    string Status,
    string? Error = null,
    Guid? ResultId = null,
    string? HolderName = null,
    DateTime? HolderSince = null,
    string? Code = null)
{
    public static SyncOutcome Applied(Guid? resultId = null) => new(SyncStatuses.Applied, ResultId: resultId);
    public static SyncOutcome Rejected(string error) => new(SyncStatuses.Rejected, error);
    public static SyncOutcome Retry() => new(SyncStatuses.Retry);
}

/// <summary>
/// Перекладає дію телефона на ті самі команди, якими користуються звичайні
/// ендпоінти, тож правила однакові. Виконавець — завжди власник сесії: чужого
/// ідентифікатора користувача з телефона не беремо.
/// </summary>
public class SyncActionExecutor(
    ISender sender,
    IToolsQueries toolsQueries,
    IToolAssignmentQueries assignmentQueries,
    IVehicleQueries vehicleQueries,
    IVehicleOperationQueries vehicleOperations,
    IUsersQueries usersQueries,
    ILocationsQueries locationsQueries,
    IActionTypeQueries actionTypeQueries,
    IPhotoSessionsQueries photoSessionQueries,
    IToolLiabilityQueries liabilityQueries,
    IDetectedToolRepository detectedTools,
    IToolStatusQueries toolStatuses,
    IDamageReports damage)
{
    private const int MaxFileBytes = 10 * 1024 * 1024;

    private static readonly string[] ReceiptTypes =
        ["image/jpeg", "image/png", "image/webp", "image/heic", "application/pdf"];

    public async Task<SyncOutcome> ExecuteAsync(
        PhoneAction action,
        DateTime occurredAt,
        UserId userId,
        Guid? dependencyResult,
        CancellationToken ct)
    {
        if (action.FileProblem is { } fileProblem)
            return SyncOutcome.Rejected(fileProblem);

        if (action.Files.Any(f => f.Content.Length == 0 || f.Content.Length > MaxFileBytes))
            return SyncOutcome.Rejected("Файл порожній або більший за 10 МБ.");

        if (action.Files.Count > CreatePhotoForDetectionCommandHandler.MaxPhotosPerSession)
            return SyncOutcome.Rejected("У сесії забагато фото: не більше 20.");

        action = action with { Data = Measured(action.Data) };
        var data = action.Data;
        // Скасувати щойно створену передачу телефон може, ще не знаючи її номера.
        var transferId = data.TransferId ?? dependencyResult ?? Guid.Empty;
        var me = userId.Value;

        return action.Type switch
        {
            SyncActionTypes.ToolTake => await TakeToolAsync(action, occurredAt, userId, ct),
            SyncActionTypes.ToolReturn => await ReturnToolAsync(action, occurredAt, userId, ct),
            SyncActionTypes.ToolTransfer => Result(await sender.Send(new InitiateToolTransferCommand
            {
                FromUserId = me,
                ToUserId = data.ToUserId ?? Guid.Empty,
                ToolId = data.ToolId ?? Guid.Empty
            }, ct), t => t.Id.Value),
            SyncActionTypes.TransferAccept => await AcceptAsync(action, occurredAt, userId, "take",
                async evidence => Result(await sender.Send(new AcceptToolTransferCommand
                { TransferId = transferId, ToUserId = me, Evidence = evidence }, ct), t => t.Id.Value), ct),
            SyncActionTypes.TransferReject => Result(await sender.Send(
                new RejectToolTransferCommand { TransferId = transferId, ToUserId = me }, ct), t => t.Id.Value),
            SyncActionTypes.TransferCancel => Result(await sender.Send(
                new CancelToolTransferCommand { TransferId = transferId, FromUserId = me }, ct), t => t.Id.Value),
            SyncActionTypes.VehicleTake => await TakeVehicleAsync(action, occurredAt, userId, ct),
            SyncActionTypes.VehicleReturn => await ReturnVehicleAsync(action, occurredAt, userId, ct),
            SyncActionTypes.VehicleTransfer => Result(await sender.Send(new InitiateVehicleTransferCommand
            {
                VehicleId = data.VehicleId ?? Guid.Empty,
                FromUserId = me,
                ToUserId = data.ToUserId ?? Guid.Empty
            }, ct), t => t.Id.Value),
            SyncActionTypes.VehicleTransferAccept => await AcceptAsync(action, occurredAt, userId, "take",
                async evidence => Result(await sender.Send(new AcceptVehicleTransferCommand
                { TransferId = transferId, ResponderUserId = me, Evidence = evidence }, ct), t => t.Id.Value), ct),
            SyncActionTypes.VehicleTransferReject => Result(await sender.Send(
                new RejectVehicleTransferCommand { TransferId = transferId, ResponderUserId = me }, ct),
                t => t.Id.Value),
            SyncActionTypes.VehicleTransferCancel => Result(await sender.Send(
                new CancelVehicleTransferCommand { TransferId = transferId, InitiatorUserId = me }, ct),
                t => t.Id.Value),
            SyncActionTypes.FuelAdd => await AddFuelAsync(action, occurredAt, userId, ct),
            SyncActionTypes.LiabilityClaim => await SubmitClaimAsync(action, userId, ct),
            SyncActionTypes.DamageReport => await ReportDamageAsync(action, occurredAt, userId, ct),
            SyncActionTypes.DamageAcknowledge => await damage.AcknowledgeAsync(
                data.DamageReportId ?? Guid.Empty, me, ct)
                ? SyncOutcome.Applied()
                : SyncOutcome.Rejected("Репорт не знайдено."),
            SyncActionTypes.ShiftStart => Result(await sender.Send(new StartWorkShiftCommand
            {
                UserId = me,
                LocationId = data.LocationId ?? Guid.Empty,
                At = occurredAt,
                Latitude = data.Latitude,
                Longitude = data.Longitude,
                Note = data.Note
            }, ct), s => s.Id),
            SyncActionTypes.ShiftEnd => Result(await sender.Send(new EndWorkShiftCommand
            {
                UserId = me,
                At = occurredAt,
                Latitude = data.Latitude,
                Longitude = data.Longitude
            }, ct), s => s.Id),
            SyncActionTypes.BreakStart or SyncActionTypes.BreakEnd => Result(await sender.Send(
                new ToggleWorkBreakCommand
                {
                    UserId = me,
                    At = occurredAt,
                    Start = action.Type == SyncActionTypes.BreakStart
                }, ct), s => s.Id),
            SyncActionTypes.ReportCreate => Result(await sender.Send(new CreateWorkReportCommand
            {
                UserId = me,
                LocationId = data.LocationId ?? Guid.Empty,
                At = occurredAt,
                Note = data.Note ?? "",
                Latitude = data.Latitude,
                Longitude = data.Longitude,
                ToolIds = data.ToolIds ?? [],
                Photos = action.Files
                    .Where(f => f.Kind == SyncFile.Photo)
                    .Select(f => new WorkReportPhotoUpload(f.Name, f.ContentType, f.Content))
                    .ToList()
            }, ct), r => r.Id),
            // Коментар до звіту, створеного ще без мережі, знає його лише за попередньою дією.
            SyncActionTypes.ReportComment => Result(await sender.Send(new CommentWorkReportCommand
            {
                ReportId = data.ReportId ?? dependencyResult ?? Guid.Empty,
                AuthorId = me,
                Privileged = false,
                Text = data.Note ?? ""
            }, ct), r => r.Id),
            SyncActionTypes.RentalHandover => Result(await sender.Send(new HandOverRentalItemCommand
            {
                ItemId = data.RentalItemId ?? Guid.Empty,
                At = occurredAt,
                Photo = RentalPhotoOf(action),
                FromQueue = true
            }, ct), r => r.Id),
            SyncActionTypes.RentalReturn => Result(await sender.Send(new ReturnRentalItemCommand
            {
                ItemId = data.RentalItemId ?? Guid.Empty,
                At = occurredAt,
                Damaged = data.Damaged,
                DamageNote = data.DamageNote,
                Photo = RentalPhotoOf(action)
            }, ct), r => r.Id),
            _ => SyncOutcome.Rejected("Сервер не знає такої дії. Оновіть застосунок.")
        };
    }

    /// <summary>
    /// JSON дозволяє 1e999, а це вже нескінченність: база її збереже, але жодна відповідь із нею не
    /// складеться. Такі координати — те саме, що їх немає; впевненість лишається в межах 0–1.
    /// </summary>
    private static SyncActionData Measured(SyncActionData data)
    {
        var known = data is { Latitude: >= -90 and <= 90, Longitude: >= -180 and <= 180 };
        return data with
        {
            Latitude = known ? data.Latitude : null,
            Longitude = known ? data.Longitude : null,
            Confidence = data.Confidence is >= 0 and <= 1 ? data.Confidence : data.Confidence > 1 ? 1 : null
        };
    }

    private static RentalPhoto? RentalPhotoOf(PhoneAction action) =>
        action.Files.FirstOrDefault(f => f.Kind == SyncFile.Photo) is { } file
            ? new RentalPhoto(file.Name, file.ContentType, file.Content)
            : null;

    private async Task<SyncOutcome> TakeToolAsync(
        PhoneAction action, DateTime occurredAt, UserId userId, CancellationToken ct)
    {
        var data = action.Data;
        var tool = Value(await toolsQueries.GetByIdAsync(new ToolId(data.ToolId ?? Guid.Empty), ct));
        if (tool is null)
            return SyncOutcome.Rejected("Інструмент не знайдено.");

        // Перемагає дія, яку сервер отримав першою; другий бачить, хто випередив.
        var active = Value(await assignmentQueries.GetActiveByToolAsync(tool.Id, ct));
        if (active is not null)
            return await TakenByAsync("Інструмент уже взято.", active.UserId, active.TakenAt, ct);
        // Перевіряємо до створення фотосесії, щоб не лишати зайвих записів.
        if (await toolStatuses.IsBlockedAsync(tool, ct))
            return SyncOutcome.Rejected("Інструмент втрачено, списано або він на обслуговуванні.");

        var location = Value(await locationsQueries.GetByIdAsync(new LocationId(data.LocationId ?? Guid.Empty), ct));
        if (location is null)
            return SyncOutcome.Rejected("Локацію не знайдено.");

        if (data.PhotoSessionId is null && !HasEvidencePhotos(action))
            return NoPhoto;

        var detected = await DetectedToolAsync(action, tool, userId, "take", ct);
        if (detected is null)
            return SyncOutcome.Retry();

        return Result(await sender.Send(new CreateToolAssignmentCommand
        {
            TakenDetectedToolId = detected.Id.Value,
            ToolId = tool.Id.Value,
            UserId = userId.Value,
            LocationId = location.Id.Value,
            DueAt = data.DueAt?.ToUniversalTime(),
            At = occurredAt,
            Evidence = EvidenceOf(data, occurredAt, userId)
        }, ct), a => a.Id.Value);
    }

    private async Task<SyncOutcome> ReturnToolAsync(
        PhoneAction action, DateTime occurredAt, UserId userId, CancellationToken ct)
    {
        var data = action.Data;
        var toolId = new ToolId(data.ToolId ?? Guid.Empty);
        var assignment = Value(await assignmentQueries.GetActiveByUserAndToolAsync(userId, toolId, ct));
        var tool = Value(await toolsQueries.GetByIdAsync(toolId, ct));
        if (assignment is null || tool is null)
            return SyncOutcome.Rejected("Інструмент уже не числиться за вами.");

        var location = Value(await locationsQueries.GetByIdAsync(new LocationId(data.LocationId ?? Guid.Empty), ct));
        if (location is null)
            return SyncOutcome.Rejected("Локацію не знайдено.");

        if (data.Damaged && string.IsNullOrWhiteSpace(data.DamageNote))
            return SyncOutcome.Rejected("Опишіть пошкодження інструмента.");

        if (data.PhotoSessionId is null && !HasEvidencePhotos(action))
            return NoPhoto;

        var detected = await DetectedToolAsync(action, tool, userId, "return", ct);
        if (detected is null)
            return SyncOutcome.Retry();

        var returned = Result(await sender.Send(new ReturnToolAssignmentCommand
        {
            ToolAssignmentId = assignment.Id.Value,
            LocationId = location.Id.Value,
            ReturnedDetectedToolId = detected.Id.Value,
            Damaged = data.Damaged,
            DamageNote = data.DamageNote,
            At = occurredAt,
            Evidence = EvidenceOf(data, occurredAt, userId)
        }, ct), a => a.Id.Value);

        if (returned.Status != SyncStatuses.Applied || !data.Damaged)
            return returned;

        // Пошкодження при поверненні — той самий репорт, що й з інших місць.
        // Відмова репорту скасовує й повернення: інакше пошкодження зникло б без сліду.
        if (await ReportReturnDamageAsync(action, occurredAt, userId, toolId, detected.PhotoSessionId.Value, ct)
            is { } refusal)
            return SyncOutcome.Rejected(refusal);
        if (action.Files.FirstOrDefault(f => f.Kind == SyncFile.Damage) is not { } photo)
            return returned;

        using var stream = new MemoryStream(photo.Content);
        var attached = Result(await sender.Send(new AttachToolAssignmentDamagePhotoCommand
        {
            ToolAssignmentId = assignment.Id.Value,
            OriginalName = photo.Name,
            ContentType = photo.ContentType,
            FileStream = stream
        }, ct), a => a.Id.Value);

        return attached.Status == SyncStatuses.Applied ? returned : attached;
    }

    private const string MissingPhoto = "Додайте фото: без нього дію не приймаємо.";
    private static SyncOutcome NoPhoto => SyncOutcome.Rejected(MissingPhoto) with { Code = "photo_required" };

    private static bool HasEvidencePhotos(PhoneAction action) =>
        action.Files.Any(f => SyncFile.Evidence.Contains(f.Kind));

    private static ActionEvidenceInput EvidenceOf(
        SyncActionData data, DateTime occurredAt, UserId userId, Guid? photoSessionId = null) => new()
        {
            ActorId = userId.Value,
            PhotoSessionId = photoSessionId ?? data.PhotoSessionId,
            Latitude = data.Latitude,
            Longitude = data.Longitude,
            Mocked = data.IsMocked,
            Manual = data.Manual,
            LowQuality = data.LowQuality,
            ClientAt = occurredAt,
            Usage = data.Usage
        };

    /// <summary>
    /// Фотосесія дії: та, що телефон уже створив онлайн, інакше нова з фото з дії.
    /// Координати — лише з телефона; (0, 0) означає, що їх немає.
    /// </summary>
    private async Task<PhotoSession?> SessionAsync(
        PhoneAction action, UserId userId, string actionTitle, CancellationToken ct)
    {
        var data = action.Data;
        if (data.PhotoSessionId is { } id
            && Value(await photoSessionQueries.GetByIdAsync(new PhotoSessionId(id), ct)) is { } existing)
            return existing;

        var actionType = Value(await actionTypeQueries.GetByTitleAsync(actionTitle, ct));
        if (actionType is null)
            return null;

        var created = await sender.Send(new CreatePhotoSessionCommand
        {
            Latitude = data.Latitude ?? 0,
            Longitude = data.Longitude ?? 0,
            ActionTypeId = actionType.Id.Value,
            UserId = userId.Value
        }, ct);
        var session = created.MatchUnsafe(s => s, _ => null);
        if (session is null)
            return null;

        foreach (var file in action.Files.Where(f => SyncFile.Evidence.Contains(f.Kind)))
        {
            using var stream = new MemoryStream(file.Content);
            var uploaded = await sender.Send(new CreatePhotoForDetectionCommand
            {
                PhotoSessionId = session.Id.Value,
                OriginalName = file.Name,
                ContentType = file.ContentType,
                FileStream = stream,
                Kind = file.Kind == SyncFile.Photo ? null : file.Kind
            }, ct);
            if (uploaded.IsLeft)
                return null;
        }

        return session;
    }

    /// <summary>
    /// Запис «що саме взяли»: вибраний працівником інструмент. Розпізнане сервер
    /// дописує зі свого розпізнавання.
    /// </summary>
    private async Task<DetectedTool?> DetectedToolAsync(
        PhoneAction action, Tool tool, UserId userId, string actionTitle, CancellationToken ct)
    {
        var data = action.Data;
        var session = await SessionAsync(action, userId, actionTitle, ct);
        if (session is null)
            return null;

        return await detectedTools.AddAsync(DetectedTool.New(
            session.Id, tool.ModelId, null, null, null, tool.SerialNumber,
            data.Confidence ?? 0, data.RedFlagged), ct);
    }

    private async Task<string?> ReportReturnDamageAsync(PhoneAction action, DateTime occurredAt, UserId userId,
        ToolId toolId, Guid returnSessionId, CancellationToken ct)
    {
        var sessionId = returnSessionId;
        var damaged = action.Files.Where(f => f.Kind == SyncFile.Damage).ToList();
        if (damaged.Count > 0)
        {
            var onlyDamage = action with
            {
                Data = action.Data with { PhotoSessionId = null },
                Files = damaged.Select(f => f with { Kind = SyncFile.Photo }).ToList()
            };
            if (await SessionAsync(onlyDamage, userId, "return", ct) is { } session)
                sessionId = session.Id.Value;
        }

        var (report, refusal) = await damage.CreateAsync(userId.Value, false, new NewDamageReport
        {
            ToolId = toolId.Value,
            Stage = "return",
            Severity = action.Data.Severity ?? "partial",
            Description = action.Data.DamageNote ?? "",
            OccurredAt = occurredAt,
            PhotoSessionId = sessionId
        }, ct);
        return report is null ? refusal : null;
    }

    private async Task<SyncOutcome> ReportDamageAsync(
        PhoneAction action, DateTime occurredAt, UserId userId, CancellationToken ct)
    {
        var data = action.Data;
        if (!HasEvidencePhotos(action) && data.PhotoSessionId is null)
            return SyncOutcome.Rejected("Додайте фото пошкодження з камери.");
        var session = await SessionAsync(action, userId, "return", ct);
        if (session is null)
            return SyncOutcome.Retry();

        var (report, refusal) = await damage.CreateAsync(userId.Value, false, new NewDamageReport
        {
            ToolId = data.ToolId,
            VehicleId = data.VehicleId,
            Stage = data.Stage ?? "card",
            Type = data.ReportType,
            Severity = data.Severity ?? "partial",
            Description = data.Description ?? data.DamageNote ?? "",
            Place = data.Place,
            Usage = data.Usage,
            OccurredAt = occurredAt,
            PhotoSessionId = session.Id.Value
        }, ct);
        return report is null ? SyncOutcome.Rejected(refusal!) : SyncOutcome.Applied(report.Id);
    }

    private async Task<SyncOutcome> AcceptAsync(
        PhoneAction action, DateTime occurredAt, UserId userId, string actionTitle,
        Func<ActionEvidenceInput, Task<SyncOutcome>> accept, CancellationToken ct)
    {
        if (action.Data.PhotoSessionId is null && !HasEvidencePhotos(action))
            return NoPhoto;

        var session = await SessionAsync(action, userId, actionTitle, ct);
        return session is null
            ? SyncOutcome.Retry()
            : await accept(EvidenceOf(action.Data, occurredAt, userId, session.Id.Value));
    }

    private async Task<SyncOutcome> TakeVehicleAsync(
        PhoneAction action, DateTime occurredAt, UserId userId, CancellationToken ct)
    {
        var data = action.Data;
        var vehicleId = new VehicleId(data.VehicleId ?? Guid.Empty);
        var active = Value(await vehicleOperations.GetActiveAssignmentAsync(vehicleId, ct));
        if (active is not null)
            return await TakenByAsync("Техніку вже взято.", active.UserId, active.TakenAt, ct);
        if (data.PhotoSessionId is null && !HasEvidencePhotos(action))
            return NoPhoto;

        var session = await SessionAsync(action, userId, "take", ct);
        if (session is null)
            return SyncOutcome.Retry();

        return Result(await sender.Send(new CreateVehicleAssignmentCommand
        {
            VehicleId = vehicleId.Value,
            UserId = userId.Value,
            TakenLocationId = data.LocationId ?? Guid.Empty,
            DueAt = data.DueAt?.ToUniversalTime(),
            At = occurredAt,
            Evidence = EvidenceOf(data, occurredAt, userId, session.Id.Value)
        }, ct), a => a.Id.Value);
    }

    private async Task<SyncOutcome> ReturnVehicleAsync(
        PhoneAction action, DateTime occurredAt, UserId userId, CancellationToken ct)
    {
        var data = action.Data;
        var vehicleId = new VehicleId(data.VehicleId ?? Guid.Empty);
        var active = Value(await vehicleOperations.GetActiveAssignmentAsync(vehicleId, ct));
        if (active is null || active.UserId != userId)
            return SyncOutcome.Rejected("Техніка вже не числиться за вами.");
        if (data.PhotoSessionId is null && !HasEvidencePhotos(action))
            return NoPhoto;

        var session = await SessionAsync(action, userId, "return", ct);
        if (session is null)
            return SyncOutcome.Retry();

        return Result(await sender.Send(new ReturnVehicleAssignmentCommand
        {
            Id = active.Id.Value,
            ReturnedLocationId = data.LocationId ?? Guid.Empty,
            At = occurredAt,
            Evidence = EvidenceOf(data, occurredAt, userId, session.Id.Value)
        }, ct), a => a.Id.Value);
    }

    private async Task<SyncOutcome> AddFuelAsync(
        PhoneAction action, DateTime occurredAt, UserId userId, CancellationToken ct)
    {
        var data = action.Data;
        if (!Enum.TryParse<FuelKind>(data.FuelKind, true, out var kind))
            return SyncOutcome.Rejected("Невідомий вид пального.");
        if (action.Files.FirstOrDefault(f => f.Kind == SyncFile.Receipt) is not { } receipt)
            return SyncOutcome.Rejected("Додайте фото чека.");

        using var stream = new MemoryStream(receipt.Content);
        return Result(await sender.Send(new CreateFuelLogCommand
        {
            VehicleId = data.VehicleId ?? Guid.Empty,
            UserId = userId.Value,
            FuelKind = kind,
            Liters = data.Liters ?? 0,
            Amount = data.Amount ?? 0,
            UsageAtEvent = data.Usage,
            FueledAt = occurredAt,
            Note = data.Note,
            OriginalName = receipt.Name,
            ContentType = receipt.ContentType,
            FileStream = stream
        }, ct), l => l.Id.Value);
    }

    private async Task<SyncOutcome> SubmitClaimAsync(PhoneAction action, UserId userId, CancellationToken ct)
    {
        var data = action.Data;
        var id = new ToolLiabilityId(data.LiabilityId ?? Guid.Empty);
        var liability = Value(await liabilityQueries.GetByIdAsync(id, ct));
        if (liability is null || liability.UserId != userId)
            return SyncOutcome.Rejected("Борг не знайдено.");

        if (action.Files.FirstOrDefault(f => f.Kind == SyncFile.Receipt) is not { } receipt
            || !ReceiptTypes.Contains(receipt.ContentType.ToLowerInvariant()))
            return SyncOutcome.Rejected("Підходять лише фото та PDF.");
        if (string.IsNullOrWhiteSpace(data.Description))
            return SyncOutcome.Rejected("Додайте опис квитанції.");

        using var stream = new MemoryStream(receipt.Content);
        return Result(await sender.Send(new SubmitToolLiabilityClaimCommand
        {
            ToolLiabilityId = id.Value,
            Description = data.Description,
            OriginalName = receipt.Name,
            ContentType = receipt.ContentType.ToLowerInvariant(),
            FileStream = stream
        }, ct), l => l.Id.Value);
    }

    private async Task<SyncOutcome> TakenByAsync(
        string message, UserId holder, DateTime since, CancellationToken ct)
    {
        var user = Value(await usersQueries.GetByIdAsync(holder, ct));
        return new SyncOutcome(SyncStatuses.Rejected, message, HolderName: user?.FullName, HolderSince: since);
    }

    /// <summary>«Взяти інструмент: BSH-0013» — щоб адміністратор зрозумів без пошуку.</summary>
    public async Task<string> DescribeAsync(PhoneAction action, CancellationToken ct)
    {
        var data = action.Data;
        var title = action.Type switch
        {
            SyncActionTypes.ToolTake => "Взяти інструмент",
            SyncActionTypes.ToolReturn => data.Damaged ? "Повернути з пошкодженням" : "Повернути інструмент",
            SyncActionTypes.ToolTransfer => "Передати інструмент",
            SyncActionTypes.TransferAccept => "Прийняти передачу",
            SyncActionTypes.TransferReject => "Відхилити передачу",
            SyncActionTypes.TransferCancel => "Скасувати передачу",
            SyncActionTypes.VehicleTake => "Взяти техніку",
            SyncActionTypes.VehicleReturn => "Повернути техніку",
            SyncActionTypes.VehicleTransfer => "Передати техніку",
            SyncActionTypes.VehicleTransferAccept => "Прийняти техніку",
            SyncActionTypes.VehicleTransferReject => "Відхилити передачу техніки",
            SyncActionTypes.VehicleTransferCancel => "Скасувати передачу техніки",
            SyncActionTypes.FuelAdd => $"Заправка {data.Liters} л на {data.Amount} грн",
            SyncActionTypes.LiabilityClaim => "Квитанція про відшкодування",
            SyncActionTypes.DamageReport => "Репорт про пошкодження",
            SyncActionTypes.DamageAcknowledge => "Підтвердження про пошкодження",
            SyncActionTypes.ShiftStart => "Почати зміну",
            SyncActionTypes.ShiftEnd => "Закінчити зміну",
            SyncActionTypes.BreakStart => "Почати перерву",
            SyncActionTypes.BreakEnd => "Закінчити перерву",
            SyncActionTypes.ReportCreate => $"Фотозвіт ({action.Files.Count} фото)",
            SyncActionTypes.ReportComment => "Коментар до фотозвіту",
            SyncActionTypes.RentalHandover => "Видати в оренду",
            SyncActionTypes.RentalReturn => data.Damaged ? "Прийняти з оренди з пошкодженням" : "Прийняти з оренди",
            _ => action.Type
        };

        string? item = null;
        if (data.ToolId is { } toolId)
            item = Value(await toolsQueries.GetByIdAsync(new ToolId(toolId), ct))?.SerialNumber;
        else if (data.VehicleId is { } vehicleId)
            item = Value(await vehicleQueries.GetByIdAsync(new VehicleId(vehicleId), ct))?.PlateNumber;

        return item is null ? title : $"{title}: {item}";
    }

    internal const string InvalidValue = InvalidValueViolation.Message;

    private static T? Value<T>(Option<T> option) where T : class =>
        option.MatchUnsafe(value => value, () => null);

    /// <summary>Збій сервера — повторити пізніше; відмова за правилами — остаточна.</summary>
    private static SyncOutcome Result<TError, TValue>(Either<TError, TValue> result, Func<TValue, Guid> id)
        where TError : Exception =>
        result.Match(
            value => SyncOutcome.Applied(id(value)),
            error => InvalidValueViolation.Is(error)
                ? SyncOutcome.Rejected(InvalidValue)
                : error.GetType().Name.StartsWith("Unhandled", StringComparison.Ordinal)
                ? SyncOutcome.Retry()
                : SyncOutcome.Rejected(error is RuleViolationException
                    || error.GetType().Name.EndsWith("EvidenceException", StringComparison.Ordinal)
                        ? error.Message : Explain(error)) with
                { Code = ErrorCodes.Of(error).Code });

    private static string Explain(Exception error) => error.GetType().Name switch
    {
        "ToolAlreadyTakenException" => "Інструмент уже взято.",
        "ToolRentedException" => "Інструмент в оренді в клієнта.",
        "ToolUnavailableException" or "ToolUnavailableForTransferException"
            => "Інструмент втрачено, списано або він на обслуговуванні.",
        "ToolTransferAssignmentClosedException" or "VehicleTransferAssignmentClosedException"
            => "Це вже повернуто: прийняти передачу не можна.",
        "ToolAssignmentAlreadyReturnedException" => "Інструмент уже повернуто.",
        "VehicleAlreadyAssignedException" => "Техніку вже взято.",
        "VehicleWrittenOffException" => "Техніку списано: взяти чи передати її не можна.",
        "ToolTransferNotPendingException" or "VehicleTransferNotPendingException"
            => "Передачу вже опрацьовано або скасовано.",
        "ToolTransferPendingAlreadyExistsException" or "VehicleTransferAlreadyPendingException"
            => "На це вже є запит на передачу.",
        "ToolNotAssignedToUserException" or "VehicleNotAssignedToUserException"
            => "Це вже не числиться за вами.",
        "ToolTransferUnauthorizedException" or "VehicleTransferUnauthorizedException"
            => "Ця передача адресована не вам.",
        "ToolTransferNotFoundException" or "VehicleTransferNotFoundException" => "Передачу не знайдено.",
        "VehicleAssignmentAlreadyReturnedException" => "Техніку вже повернуто.",
        "ToolLiabilityNotDebtException" => "Цього боргу вже немає.",
        "ToolLiabilityClaimAlreadyPendingException" => "Квитанція по цьому боргу вже на розгляді.",
        var name when name.Contains("NotFound", StringComparison.Ordinal) => "Запис уже не існує.",
        _ => "Сервер не прийняв дію."
    };
}
