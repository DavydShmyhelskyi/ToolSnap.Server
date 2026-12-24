using Api.Security;
using Application.Common.Localization;
using Application.Entities.Sync;
using Domain.Models.Sync;

namespace Api.DTOs
{
    /// <summary>Файл дії: вміст у base64, щоб уся черга йшла одним запитом.</summary>
    public record SyncFileDto(string? Kind, string? Name, string? ContentType, string? Content);

    public record SyncActionDto(
        Guid Id,
        string Type,
        DateTime OccurredAt,
        Guid? DependsOn = null,
        SyncActionData? Data = null,
        IReadOnlyList<SyncFileDto>? Files = null)
    {
        /// <summary>
        /// Погані файли не відкидають увесь запит, інакше телефон слав би той самий пакет без кінця:
        /// дія лишається без файлів і з причиною відмови.
        /// </summary>
        public PhoneAction ToAction()
        {
            var action = new PhoneAction(Id, Type, OccurredAt, DependsOn, Data ?? new SyncActionData(), []);
            var files = new List<SyncFile>();
            foreach (var source in Files ?? [])
            {
                var (file, problem) = Read(source);
                if (file is null)
                    return action with { FileProblem = problem };
                files.Add(file);
            }

            return action with { Files = files };
        }

        /// <summary>Тип файлу беремо за сигнатурою. PDF і HEIC бувають лише квитанцією про відшкодування.</summary>
        private (SyncFile? File, string? Problem) Read(SyncFileDto? source)
        {
            if (source?.Content is null)
                return (null, "Файл дії пошкоджено.");

            byte[] content;
            try
            {
                content = Convert.FromBase64String(source.Content);
            }
            catch (FormatException)
            {
                return (null, "Файл дії пошкоджено.");
            }

            var head = content.AsSpan(0, Math.Min(12, content.Length));
            var claim = Type == SyncActionTypes.LiabilityClaim && source.Kind == SyncFile.Receipt;
            var type = claim ? ImageFiles.DetectReceiptType(head) : ImageFiles.DetectType(head);
            if (type is null || content.Length > ImageFiles.MaxBytes)
                return (null, claim && content.Length is > 0 and <= (int)ImageFiles.MaxBytes
                    ? "Підходять лише фото та PDF."
                    : ImageFiles.Check(head, content.Length));

            // Назва потрібна лише для показу: через неї дію працівника відхиляти не можна.
            var name = string.IsNullOrWhiteSpace(source.Name) ? "photo" : source.Name;
            if (name.Length > 200) name = name[^200..];
            return (new SyncFile(source.Kind ?? "", name, type, content), null);
        }
    }

    /// <param name="Cursor">Позначка з минулої відповіді; <c>null</c> — прислати все.</param>
    public record SyncRequestDto(long? Cursor = null, IReadOnlyList<SyncActionDto>? Actions = null);

    public record SyncReviewRequestDto(string RefreshToken, IReadOnlyList<SyncActionDto> Actions);

    /// <summary>Інструмент і те, де він зараз.</summary>
    public record SyncToolDto(
        Guid Id,
        Guid? ToolTypeId,
        Guid? BrandId,
        Guid ModelId,
        string? SerialNumber,
        Guid ToolStatusId,
        decimal Price,
        DateTimeOffset CreatedAt,
        Guid? HolderId,
        Guid? LocationId,
        string? Nickname = null,
        // «Де інструмент»: на якому об'єкті його видано, до коли, і позначка адміністратора
        // (service, lost, written_off). Координат людини тут немає.
        Guid? TakenLocationId = null,
        DateTime? DueAt = null,
        string? Mark = null);

    public record SyncUserDto(Guid Id, string FullName, bool IsActive, double? Latitude, double? Longitude);

    public record SyncVehicleDto(
        Guid Id,
        Guid VehicleModelId,
        string? PlateNumber,
        string? Vin,
        int? YearMade,
        decimal Price,
        Guid? HolderId,
        Guid? PhotoId,
        string? Mark = null);

    /// <summary>Нові та змінені записи. Порожній розділ — у ньому нічого не змінилось.</summary>
    public record SyncSectionsDto
    {
        public IReadOnlyList<ToolTypeDto> ToolTypes { get; init; } = [];
        public IReadOnlyList<BrandDto> Brands { get; init; } = [];
        public IReadOnlyList<ModelDto> Models { get; init; } = [];
        public IReadOnlyList<VehicleBrandDto> VehicleBrands { get; init; } = [];
        public IReadOnlyList<VehicleCategoryDto> VehicleCategories { get; init; } = [];
        public IReadOnlyList<VehicleModelDto> VehicleModels { get; init; } = [];
        public IReadOnlyList<LocationDto> Locations { get; init; } = [];
        public IReadOnlyList<SyncUserDto> Users { get; init; } = [];
        public IReadOnlyList<SyncToolDto> Tools { get; init; } = [];
        public IReadOnlyList<ToolAssignmentDto> Assignments { get; init; } = [];
        public IReadOnlyList<ToolTransferDto> Transfers { get; init; } = [];
        public IReadOnlyList<ToolLiabilityDto> Liabilities { get; init; } = [];
        public IReadOnlyList<SyncVehicleDto> Vehicles { get; init; } = [];
        public IReadOnlyList<VehicleAssignmentDto> VehicleAssignments { get; init; } = [];
        public IReadOnlyList<VehicleTransferDto> VehicleTransfers { get; init; } = [];
        public IReadOnlyList<FuelLogDto> FuelLogs { get; init; } = [];

        /// <summary>Власні зміни (модуль «Робочий час»).</summary>
        public IReadOnlyList<WorkShiftDto> WorkShifts { get; init; } = [];

        /// <summary>Власні фотозвіти з рішеннями й коментарями (модуль «Фотозвіт»).</summary>
        public IReadOnlyList<WorkReportDto> WorkReports { get; init; } = [];

        /// <summary>Відкриті оренди компанії для видачі й приймання (модуль «Оренда»; без контактів клієнта).</summary>
        public IReadOnlyList<SyncRentalDto> Rentals { get; init; } = [];

        /// <summary>Щоразу повністю: невирішені репорти компанії (попередження) та власні.</summary>
        public IReadOnlyList<DamageReportDto> DamageReports { get; init; } = [];
    }

    /// <param name="Full">Це повний набір: усе, чого в ньому немає, на телефоні зайве.</param>
    /// <param name="Deleted">Розділ → ідентифікатори, яких користувачу більше не видно.</param>
    public record SyncResponseDto(
        long Cursor,
        bool Full,
        IReadOnlyList<SyncActionResult> Results,
        SyncSectionsDto Changed,
        IReadOnlyDictionary<string, IReadOnlyList<Guid>> Deleted,
        SubscriptionDto? Subscription = null,
        ContourSetDto? Contours = null,
        EditPolicyDto? EditPolicy = null);

    public record SyncProblemDto(
        Guid Id,
        Guid UserId,
        string? UserName,
        string Type,
        string Status,
        string? Summary,
        string? Error,
        DateTime OccurredAt,
        DateTime ReceivedAt,
        bool HasFile)
    {
        public string? Code => Error is null ? null : ErrorCodes.OfMessage(Error)?.Code;

        public IReadOnlyDictionary<string, string>? Params =>
            Error is null ? null : ErrorCodes.OfMessage(Error)?.Params;

        public static SyncProblemDto FromDomain(SyncAction action) => new(
            action.Id,
            action.UserId.Value,
            action.User?.FullName,
            action.Type,
            action.Status,
            action.Summary,
            action.Error,
            action.OccurredAt,
            action.ReceivedAt,
            action.FileId is not null);
    }
}
