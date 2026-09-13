namespace Domain.Models.Vehicles
{
    public record VehicleAssignmentId(Guid Value)
    {
        public static VehicleAssignmentId Empty() => new(Guid.Empty);
        public static VehicleAssignmentId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
