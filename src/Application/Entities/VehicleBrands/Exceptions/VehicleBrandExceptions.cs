using Domain.Models.Vehicles;

namespace Application.Entities.VehicleBrands.Exceptions
{
    public abstract class VehicleBrandException(
        VehicleBrandId id,
        string message,
        Exception? innerException = null) : Exception(message, innerException)
    {
        public VehicleBrandId VehicleBrandId { get; } = id;
    }

    public class VehicleBrandNotFoundException(VehicleBrandId id)
        : VehicleBrandException(id, $"Vehicle brand with id '{id}' was not found.");

    public class VehicleBrandAlreadyExistsException(VehicleBrandId id)
        : VehicleBrandException(id, $"Vehicle brand with id '{id}' already exists.");

    public class VehicleBrandInUseException(VehicleBrandId id)
        : VehicleBrandException(id, "Бренд техніки використовується, тому видалити його не можна.");

    public class UnhandledVehicleBrandException(VehicleBrandId id, Exception? innerException = null)
        : VehicleBrandException(id, "Unexpected error occured", innerException);
}
