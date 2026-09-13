using Domain.Models.Users;

namespace Domain.Models.Vehicles
{
    /// <summary>
    /// ТО, ремонт або заміна. Напрацювання на момент події зберігається тут:
    /// поточний пробіг/мотогодини техніки НЕ дублюються на самій машині, а
    /// беруться як максимум із подій.
    /// </summary>
    public class VehicleMaintenance
    {
        public VehicleMaintenanceId Id { get; }
        public VehicleId VehicleId { get; }
        public VehicleMaintenanceKind Kind { get; private set; }
        public DateTime PerformedAt { get; private set; }

        /// <summary>Пробіг або мотогодини на момент робіт (одиниця - з категорії).</summary>
        public int? UsageAtEvent { get; private set; }
        public decimal Cost { get; private set; }
        public string? Note { get; private set; }
        public DateTime? NextDueAt { get; private set; }
        public int? NextDueUsage { get; private set; }
        public DateTime CreatedAt { get; }
        public UserId? CreatedBy { get; private set; }

        // navigation properties
        public Vehicle? Vehicle { get; private set; }

        private VehicleMaintenance(
            VehicleMaintenanceId id,
            VehicleId vehicleId,
            VehicleMaintenanceKind kind,
            DateTime performedAt,
            int? usageAtEvent,
            decimal cost,
            string? note,
            DateTime? nextDueAt,
            int? nextDueUsage,
            DateTime createdAt,
            UserId? createdBy)
        {
            Id = id;
            VehicleId = vehicleId;
            Kind = kind;
            PerformedAt = performedAt;
            UsageAtEvent = usageAtEvent;
            Cost = cost;
            Note = note;
            NextDueAt = nextDueAt;
            NextDueUsage = nextDueUsage;
            CreatedAt = createdAt;
            CreatedBy = createdBy;
        }

        public static VehicleMaintenance New(
            VehicleId vehicleId,
            VehicleMaintenanceKind kind,
            DateTime performedAt,
            decimal cost,
            int? usageAtEvent = null,
            string? note = null,
            DateTime? nextDueAt = null,
            int? nextDueUsage = null,
            UserId? createdBy = null)
            => new(VehicleMaintenanceId.New(), vehicleId, kind, performedAt, usageAtEvent, cost, note,
                nextDueAt, nextDueUsage, DateTime.UtcNow, createdBy);

        public void Update(
            VehicleMaintenanceKind kind,
            DateTime performedAt,
            decimal cost,
            int? usageAtEvent,
            string? note,
            DateTime? nextDueAt,
            int? nextDueUsage)
        {
            Kind = kind;
            PerformedAt = performedAt;
            Cost = cost;
            UsageAtEvent = usageAtEvent;
            Note = note;
            NextDueAt = nextDueAt;
            NextDueUsage = nextDueUsage;
        }
    }
}
