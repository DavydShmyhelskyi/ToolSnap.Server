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

    /// <summary>Позиція оренди в синхронізації. Поля після <c>ReturnedAt</c> — лише адміністрації.</summary>
    public record SyncRentalItemDto(
        Guid Id,
        Guid ToolId,
        DateTime? HandedOverAt,
        DateTime? ReturnedAt,
        string? SerialNumber = null,
        string? ToolTitle = null,
        decimal? DailyPrice = null,
        bool? HasHandoverPhoto = null,
        bool? HasReturnPhoto = null,
        bool? IsDamaged = null,
        string? DamageNote = null,
        int? Days = null,
        decimal? Charge = null);

    /// <summary>
    /// Відкрита оренда в синхронізації телефона. Працівникові — лише те, з чого «Де інструмент» знає, що він
    /// в оренді й до якого часу: без клієнта, грошей і приміток. Поля після <c>Items</c> — лише адміністрації.
    /// Номери оренди й позиції потрібні старим версіям застосунку: без них вони не читають запис.
    /// </summary>
    public record SyncRentalDto(
        Guid Id,
        DateTime DueAt,
        bool IsOverdue,
        IReadOnlyList<SyncRentalItemDto> Items,
        Guid? RenterId = null,
        string? RenterName = null,
        string? CreatedByName = null,
        DateTime? StartsAt = null,
        DateTime? ClosedAt = null,
        string? Status = null,
        decimal? Deposit = null,
        string? Note = null,
        decimal? Charge = null,
        decimal? Paid = null,
        decimal? Balance = null,
        decimal? DepositHeld = null,
        IReadOnlyList<RentalPaymentDto>? Payments = null)
    {
        public static SyncRentalDto ForViewer(Rental rental, bool privileged)
        {
            // Телефону клієнта в застосунку немає ні в кого: він лише в панелі.
            var full = RentalDto.FromDomain(rental, withContacts: false);
            if (!privileged)
                return new SyncRentalDto(full.Id, full.DueAt, full.IsOverdue, full.Items
                    .Select(i => new SyncRentalItemDto(i.Id, i.ToolId, i.HandedOverAt, i.ReturnedAt)).ToList());

            return new SyncRentalDto(full.Id, full.DueAt, full.IsOverdue,
                full.Items.Select(i => new SyncRentalItemDto(i.Id, i.ToolId, i.HandedOverAt, i.ReturnedAt,
                    i.SerialNumber, i.ToolTitle, i.DailyPrice, i.HasHandoverPhoto, i.HasReturnPhoto, i.IsDamaged,
                    i.DamageNote, i.Days, i.Charge)).ToList(),
                full.RenterId, full.RenterName, full.CreatedByName, full.StartsAt, full.ClosedAt, full.Status,
                full.Deposit, full.Note, full.Charge, full.Paid, full.Balance, full.DepositHeld, full.Payments);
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
