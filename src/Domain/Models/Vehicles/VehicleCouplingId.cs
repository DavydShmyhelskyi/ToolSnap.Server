namespace Domain.Models.Vehicles
{
    public record VehicleCouplingId(Guid Value)
    {
        public static VehicleCouplingId Empty() => new(Guid.Empty);
        public static VehicleCouplingId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
