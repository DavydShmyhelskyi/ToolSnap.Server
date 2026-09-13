namespace Domain.Models.Vehicles
{
    /// <summary>Довідник: ОСЦПВ, КАСКО, техпаспорт, дозвіл, тахограф.</summary>
    public class VehicleDocumentType
    {
        public VehicleDocumentTypeId Id { get; }
        public string Title { get; private set; }

        // navigation properties
        public IEnumerable<VehicleDocument> Documents { get; private set; } = new List<VehicleDocument>();

        private VehicleDocumentType(VehicleDocumentTypeId id, string title)
        {
            Id = id;
            Title = title;
        }

        public static VehicleDocumentType New(string title)
            => new(VehicleDocumentTypeId.New(), title.Trim().ToLower());

        public void Update(string title) => Title = title.Trim().ToLower();
    }
}
