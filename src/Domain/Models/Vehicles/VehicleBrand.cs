namespace Domain.Models.Vehicles
{
    /// <summary>
    /// Бренди техніки ведуться окремо від брендів інструменту: спільного
    /// довідника в модулів немає за рішенням замовника.
    /// </summary>
    public class VehicleBrand : ICompanyDictionaryEntry
    {
        /// <summary><c>null</c> — системний запис, спільний для всіх компаній.</summary>
        public Guid? CompanyId { get; set; }

        public VehicleBrandId Id { get; }
        public string Title { get; private set; }

        // navigation properties
        public IEnumerable<VehicleModel> Models { get; private set; } = new List<VehicleModel>();

        private VehicleBrand(VehicleBrandId id, string title)
        {
            Id = id;
            Title = title;
        }

        public static VehicleBrand New(string title)
            => new(VehicleBrandId.New(), title.Trim().ToLower());

        public void Update(string title) => Title = title.Trim().ToLower();
    }
}
