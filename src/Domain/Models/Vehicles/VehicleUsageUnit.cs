namespace Domain.Models.Vehicles
{
    /// <summary>
    /// Чим міряється напрацювання категорії: дорожня техніка — кілометрами,
    /// спецтехніка — мотогодинами, причепи не міряються взагалі.
    /// </summary>
    public enum VehicleUsageUnit
    {
        None = 0,
        Kilometers = 1,
        EngineHours = 2
    }
}
