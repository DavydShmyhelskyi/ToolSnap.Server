using Domain.Models.Rentals;

namespace Api.DTOs
{
    public record RenterDto(Guid Id, string Name, string? Phone, string? DocumentNote, DateTime CreatedAt)
    {
        public static RenterDto FromDomain(Renter renter) =>
            new(renter.Id, renter.Name, renter.Phone, renter.DocumentNote, renter.CreatedAt);
    }

    public record CreateRenterDto(string Name, string? Phone, string? DocumentNote);

    /// <param name="Days">Діб на зараз (для повернених — до повернення); неповна доба — як повна.</param>
    public record RentalItemDto(
        Guid Id,
        Guid ToolId,
        string? SerialNumber,
        string? ToolTitle,
        decimal DailyPrice,
        DateTime? HandedOverAt,
        bool HasHandoverPhoto,
        DateTime? ReturnedAt,
        bool HasReturnPhoto,
        bool IsDamaged,
        string? DamageNote,
        int Days,
        decimal Charge);

    public record RentalPaymentDto(Guid Id, decimal Amount, string Kind, DateTime PaidAt, string? Note)
    {
        public static RentalPaymentDto FromDomain(RentalPayment payment) =>
            new(payment.Id, payment.Amount, payment.Kind, payment.PaidAt, payment.Note);
    }

    /// <param name="Charge">Нараховано за фактичні доби (сервер рахує сам).</param>
    /// <param name="Balance">Скільки ще має сплатити клієнт: нараховане мінус передоплата й остаточна оплата.</param>
    /// <param name="DepositHeld">Застава, яку компанія ще тримає.</param>
    public record RentalDto(
        Guid Id,
        Guid RenterId,
        string RenterName,
        string? RenterPhone,
        string? CreatedByName,
        DateTime StartsAt,
        DateTime DueAt,
        DateTime? ClosedAt,
        string Status,
        bool IsOverdue,
        decimal Deposit,
        string? Note,
        decimal Charge,
        decimal Paid,
        decimal Balance,
        decimal DepositHeld,
        IReadOnlyList<RentalItemDto> Items,
        IReadOnlyList<RentalPaymentDto> Payments)
    {
        public static RentalDto FromDomain(Rental rental, bool withContacts = true)
        {
            var now = DateTime.UtcNow;
            var charge = rental.Charge(now);
            var paid = rental.Paid(RentalPaymentKinds.Prepayment) + rental.Paid(RentalPaymentKinds.Final);
            return new RentalDto(
                rental.Id,
                rental.RenterId,
                rental.Renter?.Name ?? "",
                withContacts ? rental.Renter?.Phone : null,
                rental.Creator?.FullName,
                rental.StartsAt,
                rental.DueAt,
                rental.ClosedAt,
                rental.Status,
                rental.IsOverdue(now),
                rental.Deposit,
                rental.Note,
                charge,
                paid,
                rental.Status == RentalStatuses.Cancelled ? 0 : charge - paid,
                rental.Paid(RentalPaymentKinds.DepositIn) - rental.Paid(RentalPaymentKinds.DepositOut),
                rental.Items.Select(i => new RentalItemDto(
                    i.Id,
                    i.ToolId.Value,
                    i.Tool?.SerialNumber,
                    i.Tool?.Model?.Title,
                    i.DailyPrice,
                    i.HandedOverAt,
                    i.HandedOverPhotoFileId is not null,
                    i.ReturnedAt,
                    i.ReturnedPhotoFileId is not null,
                    i.IsDamaged,
                    i.DamageNote,
                    i.Days(rental.StartsAt, now),
                    i.Charge(rental.StartsAt, now))).ToList(),
                rental.Payments.OrderBy(p => p.PaidAt).Select(RentalPaymentDto.FromDomain).ToList());
        }
    }

    public record CreateRentalItemDto(Guid ToolId, decimal DailyPrice);

    public record CreateRentalDto(
        Guid RenterId,
        DateTime? StartsAt,
        DateTime DueAt,
        decimal Deposit,
        decimal Prepayment,
        string? Note,
        IReadOnlyList<CreateRentalItemDto> Items);

    public record ReturnRentalItemDto(bool Damaged, string? DamageNote);

    public record CloseRentalDto(decimal FinalPayment, decimal DepositReturned, string? Note);

    public record AddRentalPaymentDto(decimal Amount, string Kind, string? Note);

    /// <param name="Utilization">Частка днів періоду, коли інструмент був в оренді (0–1).</param>
    public record RentalToolStatsDto(Guid ToolId, string? SerialNumber, string? ToolTitle, int RentedDays, double Utilization, decimal Income);

    /// <param name="Income">Нараховано за оренди в межах періоду (за добами, що припали на період).</param>
    public record RentalStatsDto(
        DateTime From,
        DateTime To,
        int Rentals,
        int Open,
        int Overdue,
        decimal Income,
        decimal Received,
        IReadOnlyList<RentalToolStatsDto> Tools);
}
