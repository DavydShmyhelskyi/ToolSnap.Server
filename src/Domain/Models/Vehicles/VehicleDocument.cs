using Domain.Models.Files;

namespace Domain.Models.Vehicles
{
    /// <summary>
    /// Документ техніки зі строком дії - основа для нагадувань «спливає
    /// страховка». Скан лежить у files.
    /// </summary>
    public class VehicleDocument
    {
        public VehicleDocumentId Id { get; }
        public VehicleId VehicleId { get; }
        public VehicleDocumentTypeId VehicleDocumentTypeId { get; private set; }
        public string? Number { get; private set; }
        public DateTime? ValidFrom { get; private set; }
        public DateTime? ValidTo { get; private set; }
        public StoredFileId? FileId { get; private set; }
        public DateTime CreatedAt { get; }

        // computed - not persisted
        public bool IsExpired => ValidTo.HasValue && ValidTo.Value < DateTime.UtcNow;

        // navigation properties
        public Vehicle? Vehicle { get; private set; }
        public VehicleDocumentType? DocumentType { get; private set; }
        public StoredFile? File { get; private set; }

        private VehicleDocument(
            VehicleDocumentId id,
            VehicleId vehicleId,
            VehicleDocumentTypeId vehicleDocumentTypeId,
            string? number,
            DateTime? validFrom,
            DateTime? validTo,
            StoredFileId? fileId,
            DateTime createdAt)
        {
            Id = id;
            VehicleId = vehicleId;
            VehicleDocumentTypeId = vehicleDocumentTypeId;
            Number = number;
            ValidFrom = validFrom;
            ValidTo = validTo;
            FileId = fileId;
            CreatedAt = createdAt;
        }

        public static VehicleDocument New(
            VehicleId vehicleId,
            VehicleDocumentTypeId vehicleDocumentTypeId,
            string? number = null,
            DateTime? validFrom = null,
            DateTime? validTo = null,
            StoredFileId? fileId = null)
            => new(VehicleDocumentId.New(), vehicleId, vehicleDocumentTypeId, number, validFrom, validTo,
                fileId, DateTime.UtcNow);

        public void Update(
            VehicleDocumentTypeId vehicleDocumentTypeId,
            string? number,
            DateTime? validFrom,
            DateTime? validTo)
        {
            VehicleDocumentTypeId = vehicleDocumentTypeId;
            Number = number;
            ValidFrom = validFrom;
            ValidTo = validTo;
        }

        public void AttachFile(StoredFileId fileId) => FileId = fileId;
    }
}
