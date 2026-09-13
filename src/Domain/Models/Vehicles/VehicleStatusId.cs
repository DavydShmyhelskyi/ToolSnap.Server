namespace Domain.Models.Vehicles
{
    public record VehicleStatusId(Guid Value)
    {
        public static VehicleStatusId Empty() => new(Guid.Empty);
        public static VehicleStatusId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
