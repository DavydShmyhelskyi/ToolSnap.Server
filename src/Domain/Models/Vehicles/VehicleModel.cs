namespace Domain.Models.Vehicles
{
    /// <summary>
    /// Єдина точка звязку з довідниками: бренд і категорія живуть тут, а не на
    /// самій техніці (інакше vehicles мали б другий шлях до тих самих таблиць).
    /// </summary>
    public class VehicleModel : ICompanyDictionaryEntry
    {
        /// <summary><c>null</c> — системний запис, спільний для всіх компаній.</summary>
        public Guid? CompanyId { get; set; }

        public VehicleModelId Id { get; }
        public string Title { get; private set; }
        public VehicleBrandId VehicleBrandId { get; private set; }
        public VehicleCategoryId VehicleCategoryId { get; private set; }

        /// <summary>Заглушка «&lt;категорія&gt; (generic)» для техніки без точної моделі.</summary>
        public bool IsGeneric { get; private set; }

        // navigation properties
        public VehicleBrand? Brand { get; private set; }
        public VehicleCategory? Category { get; private set; }
        public IEnumerable<Vehicle> Vehicles { get; private set; } = new List<Vehicle>();

        private VehicleModel(
            VehicleModelId id,
            string title,
            VehicleBrandId vehicleBrandId,
            VehicleCategoryId vehicleCategoryId,
            bool isGeneric)
        {
            Id = id;
            Title = title;
            VehicleBrandId = vehicleBrandId;
            VehicleCategoryId = vehicleCategoryId;
            IsGeneric = isGeneric;
        }

        public static VehicleModel New(
            string title,
            VehicleBrandId vehicleBrandId,
            VehicleCategoryId vehicleCategoryId,
            bool isGeneric = false)
            => new(VehicleModelId.New(), title.Trim().ToLower(), vehicleBrandId, vehicleCategoryId, isGeneric);

        public void Update(string title, VehicleBrandId vehicleBrandId, VehicleCategoryId vehicleCategoryId)
        {
            Title = title.Trim().ToLower();
            VehicleBrandId = vehicleBrandId;
            VehicleCategoryId = vehicleCategoryId;
        }
    }
}
