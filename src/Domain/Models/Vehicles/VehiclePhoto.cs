using Domain.Models.Files;
using Domain.Models.ToolPhotos;

namespace Domain.Models.Vehicles
{
    /// <summary>
    /// Фото техніки. Тип фото беремо зі спільного довідника photo_types,
    /// а назву файлу й шлях — з files (тут лише посилання 1:1).
    /// </summary>
    public class VehiclePhoto
    {
        public VehiclePhotoId Id { get; }
        public VehicleId VehicleId { get; }
        public PhotoTypeId PhotoTypeId { get; }
        public StoredFileId FileId { get; }
        public DateTime UploadDate { get; }

        // navigation properties
        public Vehicle? Vehicle { get; private set; }
        public PhotoType? PhotoType { get; private set; }
        public StoredFile? File { get; private set; }

        private VehiclePhoto(
            VehiclePhotoId id,
            VehicleId vehicleId,
            PhotoTypeId photoTypeId,
            StoredFileId fileId,
            DateTime uploadDate)
        {
            Id = id;
            VehicleId = vehicleId;
            PhotoTypeId = photoTypeId;
            FileId = fileId;
            UploadDate = uploadDate;
        }

        public static VehiclePhoto New(VehicleId vehicleId, PhotoTypeId photoTypeId, StoredFileId fileId)
            => new(VehiclePhotoId.New(), vehicleId, photoTypeId, fileId, DateTime.UtcNow);

        public static string StoragePrefix(VehicleId vehicleId) => $"vehicles/{vehicleId.Value}";
    }
}
