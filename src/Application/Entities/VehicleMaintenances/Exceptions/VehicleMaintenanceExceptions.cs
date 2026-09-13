using Domain.Models.Vehicles;

namespace Application.Entities.VehicleMaintenances.Exceptions
{
    public abstract class VehicleMaintenanceException(
        VehicleMaintenanceId id,
        string message,
        Exception? innerException = null) : Exception(message, innerException)
    {
        public VehicleMaintenanceId VehicleMaintenanceId { get; } = id;
    }

    public class VehicleMaintenanceNotFoundException(VehicleMaintenanceId id)
        : VehicleMaintenanceException(id, $"Maintenance record '{id}' was not found.");

    public class VehicleNotFoundForMaintenanceException(VehicleId vehicleId)
        : VehicleMaintenanceException(VehicleMaintenanceId.Empty(), $"Vehicle '{vehicleId}' was not found.");

    public class UnhandledVehicleMaintenanceException(VehicleMaintenanceId id, Exception? innerException = null)
        : VehicleMaintenanceException(id, "Unexpected error occured", innerException);
}
