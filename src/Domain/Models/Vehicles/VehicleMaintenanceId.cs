namespace Domain.Models.Vehicles
{
    public record VehicleMaintenanceId(Guid Value)
    {
        public static VehicleMaintenanceId Empty() => new(Guid.Empty);
        public static VehicleMaintenanceId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
