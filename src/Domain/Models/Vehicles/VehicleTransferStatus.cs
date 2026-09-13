namespace Domain.Models.Vehicles
{
    // Той самий цикл, що й у передачі інструмента, але власний тип:
    // транспорт та інструмент навмисно не мають спільних сутностей.
    public enum VehicleTransferStatus
    {
        Pending = 0,
        Accepted = 1,
        Rejected = 2,
        Cancelled = 3
    }
}
