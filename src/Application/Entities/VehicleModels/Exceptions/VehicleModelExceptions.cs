using Domain.Models.Vehicles;

namespace Application.Entities.VehicleModels.Exceptions
{
    public abstract class VehicleModelException(
        VehicleModelId id,
        string message,
        Exception? innerException = null) : Exception(message, innerException)
    {
        public VehicleModelId VehicleModelId { get; } = id;
    }

    public class VehicleModelNotFoundException(VehicleModelId id)
        : VehicleModelException(id, $"Vehicle model with id '{id}' was not found.");

    public class VehicleModelAlreadyExistsException(VehicleModelId id)
        : VehicleModelException(id, $"Vehicle model with id '{id}' already exists.");

    public class VehicleModelInUseException(VehicleModelId id)
        : VehicleModelException(id, "Модель використовується технікою, тому видалити її не можна.");

    public class VehicleBrandNotFoundForModelException(VehicleBrandId brandId)
        : VehicleModelException(VehicleModelId.Empty(), $"Vehicle brand '{brandId}' was not found.");

    public class VehicleCategoryNotFoundForModelException(VehicleCategoryId categoryId)
        : VehicleModelException(VehicleModelId.Empty(), $"Vehicle category '{categoryId}' was not found.");

    public class UnhandledVehicleModelException(VehicleModelId id, Exception? innerException = null)
        : VehicleModelException(id, "Unexpected error occured", innerException);
}
