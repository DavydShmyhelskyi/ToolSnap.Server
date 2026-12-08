using Domain.Models.Vehicles;

namespace Application.Entities.VehicleCategories.Exceptions
{
    public abstract class VehicleCategoryException(
        VehicleCategoryId id,
        string message,
        Exception? innerException = null) : Exception(message, innerException)
    {
        public VehicleCategoryId VehicleCategoryId { get; } = id;
    }

    public class VehicleCategoryNotFoundException(VehicleCategoryId id)
        : VehicleCategoryException(id, $"Vehicle category with id '{id}' was not found.");

    public class VehicleCategoryAlreadyExistsException(VehicleCategoryId id)
        : VehicleCategoryException(id, $"Vehicle category with id '{id}' already exists.");

    public class VehicleCategoryInUseException(VehicleCategoryId id)
        : VehicleCategoryException(id, "Категорія техніки використовується, тому видалити її не можна.");

    public class UnhandledVehicleCategoryException(VehicleCategoryId id, Exception? innerException = null)
        : VehicleCategoryException(id, "Unexpected error occured", innerException);
}
