namespace Domain.Models.Vehicles
{
    public record FuelLogId(Guid Value)
    {
        public static FuelLogId Empty() => new(Guid.Empty);
        public static FuelLogId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
