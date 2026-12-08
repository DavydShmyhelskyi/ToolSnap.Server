namespace Domain.Models.Vehicles
{
    /// <summary>
    /// Категорія техніки: бус, вантажівка, причіп, екскаватор тощо.
    /// Одиниця напрацювання належить саме категорії, а не окремій машині.
    /// </summary>
    public class VehicleCategory : ICompanyDictionaryEntry
    {
        /// <summary><c>null</c> — системний запис, спільний для всіх компаній.</summary>
        public Guid? CompanyId { get; set; }

        public VehicleCategoryId Id { get; }
        public string Title { get; private set; }
        public VehicleUsageUnit UsageUnit { get; private set; }

        // navigation properties
        public IEnumerable<VehicleModel> Models { get; private set; } = new List<VehicleModel>();

        private VehicleCategory(VehicleCategoryId id, string title, VehicleUsageUnit usageUnit)
        {
            Id = id;
            Title = title;
            UsageUnit = usageUnit;
        }

        public static VehicleCategory New(string title, VehicleUsageUnit usageUnit)
            => new(VehicleCategoryId.New(), title.Trim().ToLower(), usageUnit);

        public void Update(string title, VehicleUsageUnit usageUnit)
        {
            Title = title.Trim().ToLower();
            UsageUnit = usageUnit;
        }
    }
}
