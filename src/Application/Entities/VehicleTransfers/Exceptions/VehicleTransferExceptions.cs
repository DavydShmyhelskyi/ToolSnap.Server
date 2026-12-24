using Domain.Models.Users;
using Domain.Models.Vehicles;

namespace Application.Entities.VehicleTransfers.Exceptions
{
    public abstract class VehicleTransferException(
        VehicleTransferId id,
        string message,
        Exception? innerException = null) : Exception(message, innerException)
    {
        public VehicleTransferId VehicleTransferId { get; } = id;
    }

    public class VehicleTransferNotFoundException(VehicleTransferId id)
        : VehicleTransferException(id, $"Vehicle transfer '{id}' was not found.");

    public class VehicleNotAssignedToUserException(VehicleId vehicleId, UserId userId)
        : VehicleTransferException(VehicleTransferId.Empty(),
            $"Vehicle '{vehicleId}' is not assigned to user '{userId}'.");

    public class VehicleTransferAlreadyPendingException(VehicleId vehicleId)
        : VehicleTransferException(VehicleTransferId.Empty(),
            $"Vehicle '{vehicleId}' already has a pending transfer.");

    public class VehicleTransferNotPendingException(VehicleTransferId id)
        : VehicleTransferException(id, $"Vehicle transfer '{id}' is not pending.");

    public class VehicleTransferUnauthorizedException(VehicleTransferId id)
        : VehicleTransferException(id, $"User is not allowed to respond to transfer '{id}'.");

    public class UserNotFoundForTransferException(UserId userId)
        : VehicleTransferException(VehicleTransferId.Empty(), $"User '{userId}' was not found.");

    public class VehicleTransferAssignmentClosedException(VehicleTransferId id)
        : VehicleTransferException(id, "Техніку вже повернуто: прийняти передачу не можна.");

    public class VehicleWrittenOffException()
        : VehicleTransferException(VehicleTransferId.Empty(), "Техніку списано: взяти чи передати її не можна.");

    public class VehicleTransferEvidenceException(string reason)
        : VehicleTransferException(VehicleTransferId.Empty(), reason);

    public class UnhandledVehicleTransferException(VehicleTransferId id, Exception? innerException = null)
        : VehicleTransferException(id, "Unexpected error occured", innerException);
}
