namespace Domain.Models.Vehicles
{
    public record VehicleCategoryId(Guid Value)
    {
        public static VehicleCategoryId Empty() => new(Guid.Empty);
        public static VehicleCategoryId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
