using Domain.Models.Vehicles;

namespace Api.DTOs
{
    // --- довідники ---------------------------------------------------------
    public record VehicleBrandDto(Guid Id, string Title, bool IsSystem)
    {
        public static VehicleBrandDto FromDomain(VehicleBrand brand) => new(brand.Id.Value, brand.Title, brand.CompanyId == null);
    }

    public record VehicleStatusDto(Guid Id, string Title)
    {
        public static VehicleStatusDto FromDomain(VehicleStatus status) => new(status.Id.Value, status.Title);
    }

    public record VehicleDocumentTypeDto(Guid Id, string Title, bool IsSystem)
    {
        public static VehicleDocumentTypeDto FromDomain(VehicleDocumentType type) => new(type.Id.Value, type.Title, type.CompanyId == null);
    }

    public record VehicleCategoryDto(Guid Id, string Title, string UsageUnit, bool IsSystem)
    {
        public static VehicleCategoryDto FromDomain(VehicleCategory category)
            => new(category.Id.Value, category.Title, category.UsageUnit.ToString(), category.CompanyId == null);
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
        bool IsGeneric,
        bool IsSystem)
    {
        public static VehicleModelDto FromDomain(VehicleModel model)
            => new(model.Id.Value, model.Title, model.VehicleBrandId.Value, model.VehicleCategoryId.Value, model.IsGeneric, model.CompanyId == null);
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
    /// <param name="Mark"><c>service</c>, <c>repair</c>, <c>written_off</c> або <c>null</c>.</param>
    public record VehicleSearchResultDto(
        Guid Id,
        string? PlateNumber,
        string? Vin,
        Guid? VehicleCategoryId,
        Guid VehicleModelId,
        Guid? PhotoId,
        string? Mark = null);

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
        decimal? Price = null);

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
