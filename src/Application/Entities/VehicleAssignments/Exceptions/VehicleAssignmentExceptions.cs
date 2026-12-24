using Domain.Models.Locations;
using Domain.Models.Users;
using Domain.Models.Vehicles;

namespace Application.Entities.VehicleAssignments.Exceptions
{
    public abstract class VehicleAssignmentException(
        VehicleAssignmentId id,
        string message,
        Exception? innerException = null) : Exception(message, innerException)
    {
        public VehicleAssignmentId VehicleAssignmentId { get; } = id;
    }

    public class VehicleAssignmentNotFoundException(VehicleAssignmentId id)
        : VehicleAssignmentException(id, $"Vehicle assignment '{id}' was not found.");

    public class VehicleNotFoundForAssignmentException(VehicleId vehicleId)
        : VehicleAssignmentException(VehicleAssignmentId.Empty(), $"Vehicle '{vehicleId}' was not found.");

    public class UserNotFoundForAssignmentException(UserId userId)
        : VehicleAssignmentException(VehicleAssignmentId.Empty(), $"User '{userId}' was not found.");

    public class LocationNotFoundForAssignmentException(LocationId locationId)
        : VehicleAssignmentException(VehicleAssignmentId.Empty(), $"Location '{locationId}' was not found.");

    // Техніка вже закріплена: спершу її треба повернути або передати.
    public class VehicleAlreadyAssignedException(VehicleId vehicleId)
        : VehicleAssignmentException(VehicleAssignmentId.Empty(), $"Vehicle '{vehicleId}' is already assigned.");

    /// <summary>Списану техніку не бере ніхто, навіть адміністратор: спершу їй змінюють статус.</summary>
    public class VehicleWrittenOffException()
        : VehicleAssignmentException(VehicleAssignmentId.Empty(), "Техніку списано: взяти чи передати її не можна.");

    public class VehicleAssignmentAlreadyReturnedException(VehicleAssignmentId id)
        : VehicleAssignmentException(id, $"Vehicle assignment '{id}' is already closed.");

    public class VehicleAssignmentEvidenceException(string reason)
        : VehicleAssignmentException(VehicleAssignmentId.Empty(), reason);

    public class UnhandledVehicleAssignmentException(VehicleAssignmentId id, Exception? innerException = null)
        : VehicleAssignmentException(id, "Unexpected error occured", innerException);
}
