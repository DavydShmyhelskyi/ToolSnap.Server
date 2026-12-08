namespace Domain.Models.Vehicles
{
    /// <summary>Довідник: ОСЦПВ, КАСКО, техпаспорт, дозвіл, тахограф.</summary>
    public class VehicleDocumentType : ICompanyDictionaryEntry
    {
        /// <summary><c>null</c> — системний запис, спільний для всіх компаній.</summary>
        public Guid? CompanyId { get; set; }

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
