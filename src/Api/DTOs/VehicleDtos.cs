using Domain.Models.Vehicles;

namespace Api.DTOs
{
    // --- довідники ---------------------------------------------------------
    public record VehicleBrandDto(Guid Id, string Title)
    {
        public static VehicleBrandDto FromDomain(VehicleBrand brand) => new(brand.Id.Value, brand.Title);
    }

    public record VehicleStatusDto(Guid Id, string Title)
    {
        public static VehicleStatusDto FromDomain(VehicleStatus status) => new(status.Id.Value, status.Title);
    }

    public record VehicleDocumentTypeDto(Guid Id, string Title)
    {
        public static VehicleDocumentTypeDto FromDomain(VehicleDocumentType type) => new(type.Id.Value, type.Title);
    }

    public record VehicleCategoryDto(Guid Id, string Title, string UsageUnit)
    {
        public static VehicleCategoryDto FromDomain(VehicleCategory category)
            => new(category.Id.Value, category.Title, category.UsageUnit.ToString());
    }

    public record CreateVehicleDictionaryDto(string Title);
    public record UpdateVehicleDictionaryDto(string Title);

    public record CreateVehicleCategoryDto(string Title, VehicleUsageUnit UsageUnit = VehicleUsageUnit.Kilometers);
    public record UpdateVehicleCategoryDto(string Title, VehicleUsageUnit UsageUnit = VehicleUsageUnit.Kilometers);

    // --- моделі ------------------------------------------------------------
    public record VehicleModelDto(
        Guid Id,
        string Title,
        Guid VehicleBrandId,
        Guid VehicleCategoryId,
        bool IsGeneric)
    {
        public static VehicleModelDto FromDomain(VehicleModel model)
            => new(model.Id.Value, model.Title, model.VehicleBrandId.Value, model.VehicleCategoryId.Value, model.IsGeneric);
    }

    public record CreateVehicleModelDto(string Title, Guid VehicleBrandId, Guid VehicleCategoryId);
    public record UpdateVehicleModelDto(string Title, Guid VehicleBrandId, Guid VehicleCategoryId);

    // --- техніка -----------------------------------------------------------
    public record VehicleDto(
        Guid Id,
        Guid VehicleModelId,
        Guid? VehicleCategoryId,
        Guid? VehicleBrandId,
        Guid VehicleStatusId,
        string? PlateNumber,
        string? Vin,
        int? YearMade,
        decimal Price,
        DateTime CreatedAt)
    {
        // Категорія й бренд - через модель (Include(v => v.Model) у запитах).
        public static VehicleDto FromDomain(Vehicle vehicle)
            => new(
                vehicle.Id.Value,
                vehicle.VehicleModelId.Value,
                vehicle.Model?.VehicleCategoryId.Value,
                vehicle.Model?.VehicleBrandId.Value,
                vehicle.VehicleStatusId.Value,
                vehicle.PlateNumber,
                vehicle.Vin,
                vehicle.YearMade,
                vehicle.Price,
                vehicle.CreatedAt);
    }

    /// <summary>Картка для пошуку за номером: номер + фото, по якому тицяє водій.</summary>
    public record VehicleSearchResultDto(
        Guid Id,
        string? PlateNumber,
        string? Vin,
        Guid? VehicleCategoryId,
        Guid VehicleModelId,
        Guid? PhotoId);

    public record CreateVehicleDto(
        Guid VehicleCategoryId,
        Guid VehicleStatusId,
        Guid? VehicleBrandId,
        Guid? VehicleModelId,
        string? PlateNumber,
        string? Vin,
        int? YearMade,
        decimal Price = 0);

    public record UpdateVehicleDto(
        Guid? VehicleCategoryId,
        Guid? VehicleBrandId,
        Guid? VehicleModelId,
        string? PlateNumber,
        string? Vin,
        int? YearMade,
        decimal Price = 0);

    public record ChangeVehicleStatusDto(Guid VehicleStatusId);

    // --- фото --------------------------------------------------------------
    public record VehiclePhotoDto(
        Guid Id,
        Guid VehicleId,
        Guid PhotoTypeId,
        Guid FileId,
        string OriginalName,
        DateTime UploadDate)
    {
        public static VehiclePhotoDto FromDomain(VehiclePhoto photo)
            => new(
                photo.Id.Value,
                photo.VehicleId.Value,
                photo.PhotoTypeId.Value,
                photo.FileId.Value,
                photo.File?.OriginalName ?? string.Empty,
                photo.UploadDate);
    }

    public class CreateVehiclePhotoDto
    {
        public Guid VehicleId { get; set; }
        public Guid PhotoTypeId { get; set; }
        public IFormFile File { get; set; } = default!;
    }
}
