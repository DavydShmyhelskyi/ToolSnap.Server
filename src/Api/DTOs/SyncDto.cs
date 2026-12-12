using Application.Common.Localization;
using Application.Entities.Sync;
using Domain.Models.Sync;

namespace Api.DTOs
{
    /// <summary>Файл дії: вміст у base64, щоб уся черга йшла одним запитом.</summary>
    public record SyncFileDto(string Kind, string Name, string ContentType, string Content);

    public record SyncActionDto(
        Guid Id,
        string Type,
        DateTime OccurredAt,
        Guid? DependsOn = null,
        SyncActionData? Data = null,
        IReadOnlyList<SyncFileDto>? Files = null)
    {
        public PhoneAction ToAction() => new(
            Id,
            Type,
            OccurredAt,
            DependsOn,
            Data ?? new SyncActionData(),
            (Files ?? [])
                .Select(f => new SyncFile(f.Kind, f.Name, f.ContentType, Convert.FromBase64String(f.Content)))
                .ToList());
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
        string? Nickname = null);

    public record SyncUserDto(Guid Id, string FullName, bool IsActive, double? Latitude, double? Longitude);

    public record SyncVehicleDto(
        Guid Id,
        Guid VehicleModelId,
        string? PlateNumber,
        string? Vin,
        int? YearMade,
        decimal Price,
        Guid? HolderId,
        Guid? PhotoId);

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
        public IReadOnlyList<RentalDto> Rentals { get; init; } = [];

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
