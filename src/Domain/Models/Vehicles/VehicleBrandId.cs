namespace Domain.Models.Vehicles
{
    public record VehicleBrandId(Guid Value)
    {
        public static VehicleBrandId Empty() => new(Guid.Empty);
        public static VehicleBrandId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
