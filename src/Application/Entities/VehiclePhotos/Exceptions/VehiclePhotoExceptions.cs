using Domain.Models.ToolPhotos;
using Domain.Models.Vehicles;

namespace Application.Entities.VehiclePhotos.Exceptions
{
    public abstract class VehiclePhotoException(
        VehiclePhotoId id,
        string message,
        Exception? innerException = null) : Exception(message, innerException)
    {
        public VehiclePhotoId VehiclePhotoId { get; } = id;
    }

    public class VehiclePhotoNotFoundException(VehiclePhotoId id)
        : VehiclePhotoException(id, $"Vehicle photo '{id}' was not found.");

    public class VehicleNotFoundForPhotoException(VehicleId vehicleId)
        : VehiclePhotoException(VehiclePhotoId.Empty(), $"Vehicle '{vehicleId}' was not found.");

    public class PhotoTypeNotFoundForVehiclePhotoException(PhotoTypeId photoTypeId)
        : VehiclePhotoException(VehiclePhotoId.Empty(), $"Photo type '{photoTypeId}' was not found.");

    public class UnhandledVehiclePhotoException(VehiclePhotoId id, Exception? innerException = null)
        : VehiclePhotoException(id, "Unexpected error occured", innerException);
}
