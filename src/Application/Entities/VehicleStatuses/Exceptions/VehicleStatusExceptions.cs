using Domain.Models.Vehicles;

namespace Application.Entities.VehicleStatuses.Exceptions
{
    public abstract class VehicleStatusException(
        VehicleStatusId id,
        string message,
        Exception? innerException = null) : Exception(message, innerException)
    {
        public VehicleStatusId VehicleStatusId { get; } = id;
    }

    public class VehicleStatusNotFoundException(VehicleStatusId id)
        : VehicleStatusException(id, $"Vehicle status with id '{id}' was not found.");

    public class VehicleStatusAlreadyExistsException(VehicleStatusId id)
        : VehicleStatusException(id, $"Vehicle status with id '{id}' already exists.");

    public class VehicleStatusInUseException(VehicleStatusId id)
        : VehicleStatusException(id, "Статус використовується, тому видалити його не можна.");

    public class UnhandledVehicleStatusException(VehicleStatusId id, Exception? innerException = null)
        : VehicleStatusException(id, "Unexpected error occured", innerException);
}
