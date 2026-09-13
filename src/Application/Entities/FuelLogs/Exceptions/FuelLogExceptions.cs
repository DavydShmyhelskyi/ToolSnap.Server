using Domain.Models.Users;
using Domain.Models.Vehicles;

namespace Application.Entities.FuelLogs.Exceptions
{
    public abstract class FuelLogException(
        FuelLogId id,
        string message,
        Exception? innerException = null) : Exception(message, innerException)
    {
        public FuelLogId FuelLogId { get; } = id;
    }

    public class FuelLogNotFoundException(FuelLogId id)
        : FuelLogException(id, $"Fuel log '{id}' was not found.");

    public class VehicleNotFoundForFuelLogException(VehicleId vehicleId)
        : FuelLogException(FuelLogId.Empty(), $"Vehicle '{vehicleId}' was not found.");

    public class UserNotFoundForFuelLogException(UserId userId)
        : FuelLogException(FuelLogId.Empty(), $"User '{userId}' was not found.");

    // Заправку без чека підтверджувати нічим.
    public class ReceiptRequiredException()
        : FuelLogException(FuelLogId.Empty(), "Receipt photo is required.");

    public class FuelLogAlreadyReviewedException(FuelLogId id)
        : FuelLogException(id, $"Fuel log '{id}' has already been reviewed.");

    public class UnhandledFuelLogException(FuelLogId id, Exception? innerException = null)
        : FuelLogException(id, "Unexpected error occured", innerException);
}
