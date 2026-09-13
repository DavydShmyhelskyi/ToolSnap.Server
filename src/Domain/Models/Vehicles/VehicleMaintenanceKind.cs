namespace Domain.Models.Vehicles
{
    public enum VehicleMaintenanceKind
    {
        /// <summary>Планове технічне обслуговування.</summary>
        Scheduled = 0,
        /// <summary>Позаплановий ремонт.</summary>
        Repair = 1,
        /// <summary>Заміна вузла чи витратних матеріалів.</summary>
        Replacement = 2,
        /// <summary>Огляд або діагностика.</summary>
        Inspection = 3
    }
}
