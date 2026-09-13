using Domain.Models.Vehicles;

namespace Application.Entities.VehicleDocuments.Exceptions
{
    public abstract class VehicleDocumentException(
        VehicleDocumentId id,
        string message,
        Exception? innerException = null) : Exception(message, innerException)
    {
        public VehicleDocumentId VehicleDocumentId { get; } = id;
    }

    public class VehicleDocumentNotFoundException(VehicleDocumentId id)
        : VehicleDocumentException(id, $"Vehicle document '{id}' was not found.");

    public class VehicleNotFoundForDocumentException(VehicleId vehicleId)
        : VehicleDocumentException(VehicleDocumentId.Empty(), $"Vehicle '{vehicleId}' was not found.");

    public class DocumentTypeNotFoundException(VehicleDocumentTypeId typeId)
        : VehicleDocumentException(VehicleDocumentId.Empty(), $"Document type '{typeId}' was not found.");

    public class UnhandledVehicleDocumentException(VehicleDocumentId id, Exception? innerException = null)
        : VehicleDocumentException(id, "Unexpected error occured", innerException);
}
