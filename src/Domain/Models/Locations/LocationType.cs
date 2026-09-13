namespace Domain.Models.Locations
{
    public class LocationType
    {
        public LocationTypeId Id { get; }
        // Глобальний довідник: типи локацій спільні для всіх компаній, тому company_id тут немає.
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
