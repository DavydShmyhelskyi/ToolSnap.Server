using Domain.Models.Vehicles;

namespace Application.Entities.VehicleCouplings.Exceptions
{
    public abstract class VehicleCouplingException(
        VehicleCouplingId id,
        string message,
        Exception? innerException = null) : Exception(message, innerException)
    {
        public VehicleCouplingId VehicleCouplingId { get; } = id;
    }

    public class VehicleCouplingNotFoundException(VehicleCouplingId id)
        : VehicleCouplingException(id, $"Vehicle coupling '{id}' was not found.");

    public class VehicleNotFoundForCouplingException(VehicleId vehicleId)
        : VehicleCouplingException(VehicleCouplingId.Empty(), $"Vehicle '{vehicleId}' was not found.");

    public class VehicleAlreadyCoupledException(VehicleId vehicleId)
        : VehicleCouplingException(VehicleCouplingId.Empty(), $"Vehicle '{vehicleId}' is already coupled.");

    public class SelfCouplingException(VehicleId vehicleId)
        : VehicleCouplingException(VehicleCouplingId.Empty(), $"Vehicle '{vehicleId}' cannot be coupled to itself.");

    public class VehicleCouplingAlreadyClosedException(VehicleCouplingId id)
        : VehicleCouplingException(id, $"Vehicle coupling '{id}' is already closed.");

    public class UnhandledVehicleCouplingException(VehicleCouplingId id, Exception? innerException = null)
        : VehicleCouplingException(id, "Unexpected error occured", innerException);
}
