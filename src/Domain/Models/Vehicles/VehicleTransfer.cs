using Domain.Models.Users;

namespace Domain.Models.Vehicles
{
    /// <summary>
    /// Передача техніки між водіями. Техніка відома через закріплення, тому
    /// власного vehicle_id тут немає (той самий принцип, що в tool_transfers).
    /// </summary>
    public class VehicleTransfer
    {
        public VehicleTransferId Id { get; }
        public VehicleAssignmentId VehicleAssignmentId { get; }
        public UserId FromUserId { get; }
        public UserId ToUserId { get; }
        public VehicleTransferStatus Status { get; private set; }
        public DateTime InitiatedAt { get; }
        public DateTime? RespondedAt { get; private set; }

        // navigation properties
        public VehicleAssignment? Assignment { get; private set; }
        public User? FromUser { get; private set; }
        public User? ToUser { get; private set; }

        private VehicleTransfer(
            VehicleTransferId id,
            VehicleAssignmentId vehicleAssignmentId,
            UserId fromUserId,
            UserId toUserId,
            VehicleTransferStatus status,
            DateTime initiatedAt,
            DateTime? respondedAt)
        {
            Id = id;
            VehicleAssignmentId = vehicleAssignmentId;
            FromUserId = fromUserId;
            ToUserId = toUserId;
            Status = status;
            InitiatedAt = initiatedAt;
            RespondedAt = respondedAt;
        }

        public static VehicleTransfer New(
            VehicleAssignmentId vehicleAssignmentId,
            UserId fromUserId,
            UserId toUserId)
            => new(VehicleTransferId.New(), vehicleAssignmentId, fromUserId, toUserId,
                VehicleTransferStatus.Pending, DateTime.UtcNow, null);

        public void Accept()
        {
            Status = VehicleTransferStatus.Accepted;
            RespondedAt = DateTime.UtcNow;
        }

        public void Reject()
        {
            Status = VehicleTransferStatus.Rejected;
            RespondedAt = DateTime.UtcNow;
        }

        public void Cancel()
        {
            Status = VehicleTransferStatus.Cancelled;
            RespondedAt = DateTime.UtcNow;
        }
    }
}
