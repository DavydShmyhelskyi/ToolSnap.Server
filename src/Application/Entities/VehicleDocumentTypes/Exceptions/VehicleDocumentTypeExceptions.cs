using Domain.Models.Vehicles;

namespace Application.Entities.VehicleDocumentTypes.Exceptions
{
    public abstract class VehicleDocumentTypeException(
        VehicleDocumentTypeId id,
        string message,
        Exception? innerException = null) : Exception(message, innerException)
    {
        public VehicleDocumentTypeId VehicleDocumentTypeId { get; } = id;
    }

    public class VehicleDocumentTypeNotFoundException(VehicleDocumentTypeId id)
        : VehicleDocumentTypeException(id, $"Vehicle document type with id '{id}' was not found.");

    public class VehicleDocumentTypeAlreadyExistsException(VehicleDocumentTypeId id)
        : VehicleDocumentTypeException(id, $"Vehicle document type with id '{id}' already exists.");

    public class VehicleDocumentTypeInUseException(VehicleDocumentTypeId id)
        : VehicleDocumentTypeException(id, "Тип документа використовується, тому видалити його не можна.");

    public class UnhandledVehicleDocumentTypeException(VehicleDocumentTypeId id, Exception? innerException = null)
        : VehicleDocumentTypeException(id, "Unexpected error occured", innerException);
}
