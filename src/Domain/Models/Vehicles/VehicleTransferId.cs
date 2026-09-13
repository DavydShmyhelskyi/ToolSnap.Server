namespace Domain.Models.Vehicles
{
    public record VehicleTransferId(Guid Value)
    {
        public static VehicleTransferId Empty() => new(Guid.Empty);
        public static VehicleTransferId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
