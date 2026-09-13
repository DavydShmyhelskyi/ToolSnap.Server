namespace Domain.Models.Vehicles
{
    public record VehicleModelId(Guid Value)
    {
        public static VehicleModelId Empty() => new(Guid.Empty);
        public static VehicleModelId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
