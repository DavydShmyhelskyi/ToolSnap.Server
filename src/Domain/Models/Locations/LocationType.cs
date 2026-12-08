namespace Domain.Models.Locations
{
    public class LocationType : ICompanyDictionaryEntry
    {
        /// <summary><c>null</c> — системний запис, спільний для всіх компаній.</summary>
        public Guid? CompanyId { get; set; }

        public LocationTypeId Id { get; }
        public string Title { get; private set; }

        // navigation properties
        public IEnumerable<Location> Locations { get; private set; } = new List<Location>();

        private LocationType(LocationTypeId id, string title)
        {
            Id = id;
            Title = title;
        }

        public static LocationType New(string title)
            => new(LocationTypeId.New(), title.Trim().ToLower());

        public void Update(string title)
            => Title = title.Trim().ToLower();
    }
}
