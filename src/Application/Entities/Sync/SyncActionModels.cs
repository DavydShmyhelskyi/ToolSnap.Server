using Application.Common.Localization;

namespace Application.Entities.Sync;

/// <summary>Типи дій, які телефон ставить у чергу.</summary>
public static class SyncActionTypes
{
    public const string ToolTake = "tool.take";
    public const string ToolReturn = "tool.return";
    public const string ToolTransfer = "tool.transfer";
    public const string TransferAccept = "transfer.accept";
    public const string TransferReject = "transfer.reject";
    public const string TransferCancel = "transfer.cancel";
    public const string VehicleTake = "vehicle.take";
    public const string VehicleReturn = "vehicle.return";
    public const string VehicleTransfer = "vehicle.transfer";
    public const string VehicleTransferAccept = "vehicleTransfer.accept";
    public const string VehicleTransferReject = "vehicleTransfer.reject";
    public const string VehicleTransferCancel = "vehicleTransfer.cancel";
    public const string FuelAdd = "fuel.add";
    public const string LiabilityClaim = "liability.claim";
    public const string DamageReport = "damage.report";
    public const string DamageAcknowledge = "damage.acknowledge";
    public const string ShiftStart = "shift.start";
    public const string ShiftEnd = "shift.end";
    public const string BreakStart = "break.start";
    public const string BreakEnd = "break.end";
    public const string ReportCreate = "report.create";
    public const string ReportComment = "report.comment";
    public const string RentalHandover = "rental.handover";
    public const string RentalReturn = "rental.return";

    /// <summary>Модуль, якому належить дія; <c>null</c> — основний облік.</summary>
    public static string? ModuleOf(string type) => type.Split('.')[0] switch
    {
        "shift" or "break" => Domain.Models.Modules.ModuleNames.WorkTime,
        "report" => Domain.Models.Modules.ModuleNames.WorkReport,
        "rental" => Domain.Models.Modules.ModuleNames.ToolRental,
        _ => null
    };
}

/// <summary>Параметри дії; які саме потрібні, залежить від її типу.</summary>
public record SyncActionData
{
    public Guid? ToolId { get; init; }
    public Guid? VehicleId { get; init; }
    public Guid? LocationId { get; init; }
    public Guid? ToUserId { get; init; }
    public Guid? TransferId { get; init; }
    public Guid? LiabilityId { get; init; }
    public Guid? ReportId { get; init; }
    public Guid? RentalItemId { get; init; }

    /// <summary>Інструменти, якими працювали (фотозвіт).</summary>
    public IReadOnlyList<Guid>? ToolIds { get; init; }

    /// <summary>Фотосесія, яку телефон уже створив для розпізнавання онлайн.</summary>
    public Guid? PhotoSessionId { get; init; }

    public DateTime? DueAt { get; init; }
    public bool Damaged { get; init; }
    public string? DamageNote { get; init; }
    public string? Description { get; init; }
    public string? FuelKind { get; init; }
    public decimal? Liters { get; init; }
    public decimal? Amount { get; init; }
    public int? Usage { get; init; }
    public string? Note { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public float? Confidence { get; init; }
    public Guid? DamageReportId { get; init; }
    public string? Stage { get; init; }
    public string? Severity { get; init; }
    public string? ReportType { get; init; }
    public string? Place { get; init; }

    /// <summary>Телефон виявив підроблену геопозицію.</summary>
    public bool IsMocked { get; init; }

    /// <summary>Інструмент вибрано вручну.</summary>
    public bool Manual { get; init; }

    /// <summary>Інструмент визначено за QR-наліпкою.</summary>
    public bool ViaQr { get; init; }

    /// <summary>
    /// Компанія вимкнула QR, а дія з ним ще прийшла з черги телефона: вона не губиться, але йде як вибір
    /// вручну — з позначкою для адміністратора.
    /// </summary>
    public SyncActionData WithoutQr() => ViaQr ? this with { ViaQr = false, Manual = true } : this;

    /// <summary>Фото не пройшли перевірку якості після трьох спроб.</summary>
    public bool LowQuality { get; init; }
    public bool RedFlagged { get; init; }
}

/// <param name="Kind">
/// <c>photo</c> — знімок інструмента; для техніки <c>front</c>, <c>back</c>, <c>left</c>, <c>right</c>,
/// <c>dashboard</c>; <c>damage</c>, <c>receipt</c>.
/// </param>
public record SyncFile(string Kind, string Name, string ContentType, byte[] Content)
{
    public const string Photo = "photo";
    public const string Damage = "damage";
    public const string Receipt = "receipt";

    /// <summary>Знімки, які стають доказом дії.</summary>
    public static readonly IReadOnlyList<string> Evidence = [Photo, "front", "back", "left", "right", "dashboard"];
}

public record PhoneAction(
    Guid Id,
    string Type,
    DateTime OccurredAt,
    Guid? DependsOn,
    SyncActionData Data,
    IReadOnlyList<SyncFile> Files)
{
    /// <summary>Чому файли дії не прийнято. Відхиляється лише ця дія, решта черги йде далі.</summary>
    public string? FileProblem { get; init; }
}

/// <param name="HolderName">Хто випередив, якщо інструмент чи техніку вже взяли.</param>
public record SyncActionResult(
    Guid Id,
    string Status,
    string? Error = null,
    string? HolderName = null,
    DateTime? HolderSince = null,
    string? Code = null)
{
    /// <summary>Код тексту відмови з каталогу; інакше той, що визначено за типом винятку.</summary>
    public string? Code { get; init; } =
        (Error is null ? null : ErrorCodes.OfMessage(Error)?.Code) ?? Code;

    public IReadOnlyDictionary<string, string>? Params =>
        Error is null ? null : ErrorCodes.OfMessage(Error)?.Params;
}
