using Domain.Models.Files;
using Domain.Models.Users;

namespace Domain.Models.Vehicles
{
    /// <summary>
    /// Заправка. Водій вносить її з фото чека, а адміністратор підтверджує:
    /// до підтвердження сума не рахується у витрати.
    /// </summary>
    public class FuelLog
    {
        public FuelLogId Id { get; }
        public VehicleId VehicleId { get; }

        /// <summary>Хто заправляв (знімок: закріплення може змінитись).</summary>
        public UserId UserId { get; }
        public FuelKind FuelKind { get; private set; }
        public decimal Liters { get; private set; }
        public decimal Amount { get; private set; }

        /// <summary>Пробіг/мотогодини на момент заправки.</summary>
        public int? UsageAtEvent { get; private set; }

        /// <summary>Фото чека або квитанції - обовязкове для підтвердження.</summary>
        public StoredFileId ReceiptFileId { get; private set; }

        public FuelLogStatus Status { get; private set; }
        public string? Note { get; private set; }
        public DateTime FueledAt { get; private set; }
        public DateTime CreatedAt { get; }
        public UserId? ApprovedBy { get; private set; }
        public DateTime? ApprovedAt { get; private set; }

        // computed - not persisted
        public bool IsPending => Status == FuelLogStatus.Pending;

        // navigation properties
        public Vehicle? Vehicle { get; private set; }
        public User? User { get; private set; }
        public StoredFile? Receipt { get; private set; }

        private FuelLog(
            FuelLogId id,
            VehicleId vehicleId,
            UserId userId,
            FuelKind fuelKind,
            decimal liters,
            decimal amount,
            int? usageAtEvent,
            StoredFileId receiptFileId,
            FuelLogStatus status,
            string? note,
            DateTime fueledAt,
            DateTime createdAt)
        {
            Id = id;
            VehicleId = vehicleId;
            UserId = userId;
            FuelKind = fuelKind;
            Liters = liters;
            Amount = amount;
            UsageAtEvent = usageAtEvent;
            ReceiptFileId = receiptFileId;
            Status = status;
            Note = note;
            FueledAt = fueledAt;
            CreatedAt = createdAt;
        }

        public static FuelLog New(
            VehicleId vehicleId,
            UserId userId,
            FuelKind fuelKind,
            decimal liters,
            decimal amount,
            StoredFileId receiptFileId,
            DateTime fueledAt,
            int? usageAtEvent = null,
            string? note = null)
            => new(FuelLogId.New(), vehicleId, userId, fuelKind, liters, amount, usageAtEvent,
                receiptFileId, FuelLogStatus.Pending, note, fueledAt, DateTime.UtcNow);

        public void Approve(UserId approvedBy)
        {
            Status = FuelLogStatus.Approved;
            ApprovedBy = approvedBy;
            ApprovedAt = DateTime.UtcNow;
        }

        public void Reject(UserId approvedBy, string? note)
        {
            Status = FuelLogStatus.Rejected;
            ApprovedBy = approvedBy;
            ApprovedAt = DateTime.UtcNow;
            Note = note ?? Note;
        }
    }
}
