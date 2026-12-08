namespace Domain.Models.Sync;

/// <summary>Розділи локальної бази телефона — вони ж назви у відповіді синхронізації.</summary>
public static class SyncSectionNames
{
    public const string ToolTypes = "toolTypes";
    public const string Brands = "brands";
    public const string Models = "models";
    public const string VehicleBrands = "vehicleBrands";
    public const string VehicleCategories = "vehicleCategories";
    public const string VehicleModels = "vehicleModels";
    public const string Locations = "locations";
    public const string Users = "users";
    public const string Tools = "tools";
    public const string Assignments = "assignments";
    public const string Transfers = "transfers";
    public const string Liabilities = "liabilities";
    public const string Vehicles = "vehicles";
    public const string VehicleAssignments = "vehicleAssignments";
    public const string VehicleTransfers = "vehicleTransfers";
    public const string FuelLogs = "fuelLogs";
}

/// <summary>
/// Рядок журналу змін: «цей запис змінився або зник». Телефон отримує лише те,
/// що з'явилося в журналі після його позначки.
/// </summary>
public class SyncChange
{
    public long Id { get; private set; }

    /// <summary><c>null</c> — системний довідник, спільний для всіх компаній.</summary>
    public Guid? CompanyId { get; private set; }

    public string Section { get; private set; }
    public Guid EntityId { get; private set; }

    /// <summary>
    /// Транзакція, що зробила зміну (заповнює база). Позначка телефона — найстаріша
    /// ще не завершена транзакція, тому зміни паралельних записів не губляться.
    /// </summary>
    public long TransactionId { get; private set; }

    private SyncChange(Guid? companyId, string section, Guid entityId)
    {
        CompanyId = companyId;
        Section = section;
        EntityId = entityId;
    }

    public static SyncChange New(Guid? companyId, string section, Guid entityId)
        => new(companyId, section, entityId);
}
