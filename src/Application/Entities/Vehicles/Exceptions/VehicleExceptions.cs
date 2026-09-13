using Domain.Models.Vehicles;

namespace Application.Entities.Vehicles.Exceptions
{
    public abstract class VehicleException(
        VehicleId id,
        string message,
        Exception? innerException = null) : Exception(message, innerException)
    {
        public VehicleId VehicleId { get; } = id;
    }

    public class VehicleNotFoundException(VehicleId id)
        : VehicleException(id, $"Vehicle with id '{id}' was not found.");

    public class VehicleAlreadyExistsException(VehicleId id)
        : VehicleException(id, $"Vehicle with the same plate number or VIN already exists.");

    public class VehicleInUseException(VehicleId id)
        : VehicleException(id, $"Vehicle '{id}' has related records and cannot be deleted.");

    public class VehicleStatusNotFoundException(VehicleStatusId statusId)
        : VehicleException(VehicleId.Empty(), $"Vehicle status '{statusId}' was not found.");

    public class VehicleCategoryNotFoundException(VehicleCategoryId categoryId)
        : VehicleException(VehicleId.Empty(), $"Vehicle category '{categoryId}' was not found.");

    public class VehicleBrandNotFoundException(VehicleBrandId brandId)
        : VehicleException(VehicleId.Empty(), $"Vehicle brand '{brandId}' was not found.");

    public class VehicleModelNotFoundForVehicleException(VehicleModelId modelId)
        : VehicleException(VehicleId.Empty(), $"Vehicle model '{modelId}' was not found.");

    // Категорія й бренд техніки визначаються моделлю, тому розбіжність між
    // присланими значеннями й моделлю - помилка запиту.
    public class VehicleModelMismatchException(VehicleModelId modelId)
        : VehicleException(VehicleId.Empty(), $"Vehicle model '{modelId}' belongs to another category or brand.");

    public class UnhandledVehicleException(VehicleId id, Exception? innerException = null)
        : VehicleException(id, "Unexpected error occured", innerException);
}
