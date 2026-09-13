namespace Domain.Models.Vehicles
{
    /// <summary>
    /// Заправку вносить водій із фото чека, а підтверджує адміністратор —
    /// до підтвердження вона не потрапляє у витрати.
    /// </summary>
    public enum FuelLogStatus
    {
        Pending = 0,
        Approved = 1,
        Rejected = 2
    }
}
