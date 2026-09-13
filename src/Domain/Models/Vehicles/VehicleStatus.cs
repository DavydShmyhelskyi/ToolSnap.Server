namespace Domain.Models.Vehicles
{
    /// <summary>Стан експлуатації: в роботі, на ТО, в ремонті, списана.</summary>
    public class VehicleStatus
    {
        public VehicleStatusId Id { get; }
        public string Title { get; private set; }

        // navigation properties
        public IEnumerable<Vehicle> Vehicles { get; private set; } = new List<Vehicle>();

        private VehicleStatus(VehicleStatusId id, string title)
        {
            Id = id;
            Title = title;
        }

        public static VehicleStatus New(string title)
            => new(VehicleStatusId.New(), title.Trim().ToLower());

        public void Update(string title) => Title = title.Trim().ToLower();
    }
}
