namespace Domain.Models.Vehicles
{
    /// <summary>
    /// Зчіпка: тягач + причіп/агрегат на певний період. Обидві сторони —
    /// самостійні одиниці техніки, тому агрегат може стояти в іншій локації
    /// й бути закріпленим за іншим водієм, поки він не зчеплений.
    /// </summary>
    public class VehicleCoupling
    {
        public VehicleCouplingId Id { get; }
        public VehicleId TractorVehicleId { get; }
        public VehicleId TrailerVehicleId { get; }
        public DateTime CoupledAt { get; }
        public DateTime? UncoupledAt { get; private set; }

        // computed - not persisted
        public bool IsActive => UncoupledAt == null;

        // navigation properties
        public Vehicle? Tractor { get; private set; }
        public Vehicle? Trailer { get; private set; }

        private VehicleCoupling(
            VehicleCouplingId id,
            VehicleId tractorVehicleId,
            VehicleId trailerVehicleId,
            DateTime coupledAt,
            DateTime? uncoupledAt)
        {
            Id = id;
            TractorVehicleId = tractorVehicleId;
            TrailerVehicleId = trailerVehicleId;
            CoupledAt = coupledAt;
            UncoupledAt = uncoupledAt;
        }

        public static VehicleCoupling New(VehicleId tractorVehicleId, VehicleId trailerVehicleId)
            => new(VehicleCouplingId.New(), tractorVehicleId, trailerVehicleId, DateTime.UtcNow, null);

        public void Uncouple() => UncoupledAt = DateTime.UtcNow;
    }
}
