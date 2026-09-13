namespace Domain.Models.Vehicles
{
    public record VehicleDocumentTypeId(Guid Value)
    {
        public static VehicleDocumentTypeId Empty() => new(Guid.Empty);
        public static VehicleDocumentTypeId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
