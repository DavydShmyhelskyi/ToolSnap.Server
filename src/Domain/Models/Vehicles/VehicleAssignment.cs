using Domain.Models.Locations;
using Domain.Models.Users;

namespace Domain.Models.Vehicles
{
    /// <summary>
    /// Закріплення техніки за водієм. Форма та сама, що й у видачі інструмента,
    /// але окрема сутність: транспорт та інструмент не змішуються.
    /// </summary>
    public class VehicleAssignment
    {
        public VehicleAssignmentId Id { get; }
        public VehicleId VehicleId { get; private set; }
        public UserId UserId { get; private set; }
        public LocationId TakenLocationId { get; private set; }
        public LocationId? ReturnedLocationId { get; private set; }
        public DateTime TakenAt { get; }
        public DateTime? ReturnedAt { get; private set; }
        public DateTime? DueAt { get; private set; }

        // computed - not persisted
        public bool IsOverdue => DueAt.HasValue && ReturnedAt == null && DueAt.Value < DateTime.UtcNow;

        // navigation properties
        public Vehicle? Vehicle { get; private set; }
        public User? User { get; private set; }
        public Location? TakenLocation { get; private set; }
        public Location? ReturnedLocation { get; private set; }

        private VehicleAssignment(
            VehicleAssignmentId id,
            VehicleId vehicleId,
            UserId userId,
            LocationId takenLocationId,
            LocationId? returnedLocationId,
            DateTime takenAt,
            DateTime? returnedAt,
            DateTime? dueAt)
        {
            Id = id;
            VehicleId = vehicleId;
            UserId = userId;
            TakenLocationId = takenLocationId;
            ReturnedLocationId = returnedLocationId;
            TakenAt = takenAt;
            ReturnedAt = returnedAt;
            DueAt = dueAt;
        }

        public static VehicleAssignment New(
            VehicleId vehicleId,
            UserId userId,
            LocationId takenLocationId,
            DateTime? dueAt = null,
            DateTime? takenAt = null)
            => new(VehicleAssignmentId.New(), vehicleId, userId, takenLocationId, null,
                takenAt ?? DateTime.UtcNow, null, dueAt);

        public void Return(LocationId returnedLocationId, DateTime? at = null)
        {
            ReturnedLocationId = returnedLocationId;
            ReturnedAt = at is null ? DateTime.UtcNow : at < TakenAt ? TakenAt : at;
        }

        public void Transfer(UserId newUserId) => UserId = newUserId;

        public void SetDue(DateTime? dueAt) => DueAt = dueAt;
    }
}
