namespace Domain.Models.Vehicles
{
    public record VehicleDocumentId(Guid Value)
    {
        public static VehicleDocumentId Empty() => new(Guid.Empty);
        public static VehicleDocumentId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
