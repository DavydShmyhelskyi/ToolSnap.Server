using Domain.Models.ToolPhotos;

namespace Domain.Models.Vehicles
{
    /// <summary>
    /// Одиниця техніки. Причіп чи навісний агрегат — теж окремий Vehicle:
    /// він має власну локацію й закріплення, а зчіпка з тягачем описується
    /// окремою сутністю VehicleCoupling.
    /// </summary>
    public class Vehicle : ITenantOwned
    {
        public VehicleId Id { get; }
        public Guid CompanyId { get; set; }

        // Категорія і бренд читаються через модель (3НФ: власних колонок немає).
        public VehicleModelId VehicleModelId { get; private set; }
        public VehicleStatusId VehicleStatusId { get; private set; }

        /// <summary>Держномер; у спецтехніки може бути відсутній.</summary>
        public string? PlateNumber { get; private set; }
        public string? Vin { get; private set; }
        public int? YearMade { get; private set; }
        public decimal Price { get; private set; }
        public DateTime CreatedAt { get; }

        // navigation properties
        public VehicleModel? Model { get; private set; }
        public VehicleStatus? Status { get; private set; }
        public IEnumerable<VehiclePhoto> Photos { get; private set; } = new List<VehiclePhoto>();
        public IEnumerable<VehicleAssignment> Assignments { get; private set; } = new List<VehicleAssignment>();

        // Зручні проєкції для DTO (працюють, коли Model підвантажено).
        public VehicleCategoryId? VehicleCategoryId => Model?.VehicleCategoryId;
        public VehicleBrandId? VehicleBrandId => Model?.VehicleBrandId;

        private Vehicle(
            VehicleId id,
            VehicleModelId vehicleModelId,
            VehicleStatusId vehicleStatusId,
            string? plateNumber,
            string? vin,
            int? yearMade,
            decimal price,
            DateTime createdAt)
        {
            Id = id;
            VehicleModelId = vehicleModelId;
            VehicleStatusId = vehicleStatusId;
            PlateNumber = plateNumber;
            Vin = vin;
            YearMade = yearMade;
            Price = price;
            CreatedAt = createdAt;
        }

        public static Vehicle New(
            VehicleModelId vehicleModelId,
            VehicleStatusId vehicleStatusId,
            string? plateNumber = null,
            string? vin = null,
            int? yearMade = null,
            decimal price = 0)
        {
            return new Vehicle(
                VehicleId.New(),
                vehicleModelId,
                vehicleStatusId,
                Normalize(plateNumber),
                Normalize(vin),
                yearMade,
                price,
                DateTime.UtcNow);
        }

        public void Update(
            VehicleModelId vehicleModelId,
            string? plateNumber,
            string? vin,
            int? yearMade,
            decimal price)
        {
            VehicleModelId = vehicleModelId;
            PlateNumber = Normalize(plateNumber);
            Vin = Normalize(vin);
            YearMade = yearMade;
            Price = price;
        }

        public void ChangeStatus(VehicleStatusId vehicleStatusId) => VehicleStatusId = vehicleStatusId;

        // Номер і VIN зберігаємо у верхньому регістрі без пробілів: пошук
        // за частиною номера має працювати незалежно від того, як його ввели.
        private static string? Normalize(string? value)
            => string.IsNullOrWhiteSpace(value) ? null : value.Trim().Replace(" ", string.Empty).ToUpper();
    }
}
