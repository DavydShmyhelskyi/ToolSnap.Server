namespace Domain.Models.Vehicles
{
    public record VehiclePhotoId(Guid Value)
    {
        public static VehiclePhotoId Empty() => new(Guid.Empty);
        public static VehiclePhotoId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
