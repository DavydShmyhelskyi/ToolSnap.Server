using Domain.Models.Files;
using Domain.Models.Tools;
using Domain.Models.Users;

namespace Domain.Models.Rentals;

/// <summary>Клієнт, якому компанія здає інструмент. Не користувач системи.</summary>
public class Renter : ITenantOwned
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; set; }
    public string Name { get; private set; }

    /// <summary>Шифрується, як телефони користувачів.</summary>
    public string? Phone { get; private set; }

    /// <summary>Документ клієнта (серія, номер) — теж шифрується.</summary>
    public string? DocumentNote { get; private set; }

    public DateTime CreatedAt { get; private set; }

    private Renter(Guid id, string name, string? phone, string? documentNote, DateTime createdAt)
    {
        Id = id;
        Name = name;
        Phone = phone;
        DocumentNote = documentNote;
        CreatedAt = createdAt;
    }

    public static Renter New(string name, string? phone, string? documentNote) =>
        new(Guid.NewGuid(), name, phone, documentNote, DateTime.UtcNow);
}

public static class RentalStatuses
{
    public const string Open = "open";
    public const string Closed = "closed";
    public const string Cancelled = "cancelled";
}

public static class RentalPaymentKinds
{
    public const string Prepayment = "prepayment";
    public const string Final = "final";
    public const string DepositIn = "deposit_in";
    public const string DepositOut = "deposit_out";

    public static readonly IReadOnlyList<string> All = [Prepayment, Final, DepositIn, DepositOut];
}

/// <summary>
/// Оренда: компанія здає свій інструмент клієнту на строк. Окремий потік від видач
/// працівникам: <c>tool_assignments</c> не змінюється, але інструмент не може бути
/// одночасно в оренді й на руках у працівника.
/// </summary>
public class Rental : ITenantOwned
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; set; }
    public Guid RenterId { get; private set; }
    public Renter? Renter { get; private set; }
    public UserId CreatedBy { get; private set; }
    public User? Creator { get; private set; }
    public DateTime StartsAt { get; private set; }
    public DateTime DueAt { get; private set; }
    public DateTime? ClosedAt { get; private set; }
    public decimal Deposit { get; private set; }
    public string Status { get; private set; }
    public string? Note { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public ICollection<RentalItem> Items { get; private set; } = [];
    public ICollection<RentalPayment> Payments { get; private set; } = [];

    private Rental(Guid id, Guid renterId, UserId createdBy, DateTime startsAt, DateTime dueAt, decimal deposit,
        string? note)
    {
        Id = id;
        RenterId = renterId;
        CreatedBy = createdBy;
        StartsAt = startsAt;
        DueAt = dueAt;
        Deposit = deposit;
        Note = note;
        Status = RentalStatuses.Open;
        CreatedAt = DateTime.UtcNow;
    }

    public static Rental New(Guid companyId, Guid renterId, UserId createdBy, DateTime startsAt, DateTime dueAt,
        decimal deposit, string? note) =>
        new(Guid.NewGuid(), renterId, createdBy, startsAt, dueAt, deposit, note) { CompanyId = companyId };

    public static string StoragePrefix(Guid rentalId) => $"rentals/{rentalId}";

    public bool IsOpen => Status == RentalStatuses.Open;

    public bool IsOverdue(DateTime now) => IsOpen && now > DueAt && Items.Any(i => i.ReturnedAt is null);

    public RentalItem AddItem(ToolId toolId, decimal dailyPrice)
    {
        var item = RentalItem.New(Id, toolId, dailyPrice);
        Items.Add(item);
        return item;
    }

    /// <summary>Нарахування за фактичні доби (неповна доба — як повна) по всіх позиціях.</summary>
    public decimal Charge(DateTime now) => Items.Sum(i => i.Charge(StartsAt, now));

    public decimal Paid(string kind) => Payments.Where(p => p.Kind == kind).Sum(p => p.Amount);

    public RentalPayment AddPayment(decimal amount, string kind, DateTime at, UserId recordedBy, string? note)
    {
        var payment = RentalPayment.New(Id, amount, kind, at, recordedBy, note);
        Payments.Add(payment);
        return payment;
    }

    public void Close(DateTime at)
    {
        Status = RentalStatuses.Closed;
        ClosedAt = at;
    }

    /// <summary>Помилково створена оренда: інструмент звільняється, нарахувань немає.</summary>
    public void Cancel(DateTime at)
    {
        foreach (var item in Items.Where(i => i.ReturnedAt is null))
            item.Release(at);
        Status = RentalStatuses.Cancelled;
        ClosedAt = at;
    }
}

public class RentalItem
{
    public Guid Id { get; private set; }
    public Guid RentalId { get; private set; }
    public Rental? Rental { get; private set; }
    public ToolId ToolId { get; private set; }
    public Tool? Tool { get; private set; }

    /// <summary>Ціна за добу на момент оренди (знімок).</summary>
    public decimal DailyPrice { get; private set; }

    public DateTime? HandedOverAt { get; private set; }
    public StoredFileId? HandedOverPhotoFileId { get; private set; }
    public DateTime? ReturnedAt { get; private set; }
    public StoredFileId? ReturnedPhotoFileId { get; private set; }
    public bool IsDamaged { get; private set; }
    public string? DamageNote { get; private set; }

    private RentalItem(Guid id, Guid rentalId, ToolId toolId, decimal dailyPrice)
    {
        Id = id;
        RentalId = rentalId;
        ToolId = toolId;
        DailyPrice = dailyPrice;
    }

    public static RentalItem New(Guid rentalId, ToolId toolId, decimal dailyPrice) =>
        new(Guid.NewGuid(), rentalId, toolId, dailyPrice);

    public void HandOver(DateTime at, StoredFileId? photo)
    {
        HandedOverAt = at;
        HandedOverPhotoFileId = photo ?? HandedOverPhotoFileId;
    }

    public void Return(DateTime at, bool damaged, string? damageNote, StoredFileId? photo)
    {
        ReturnedAt = at;
        IsDamaged = damaged;
        DamageNote = damaged ? damageNote : null;
        ReturnedPhotoFileId = photo;
    }

    /// <summary>Скасування: інструмент вільний, хоча фізично його не повертали.</summary>
    public void Release(DateTime at) => ReturnedAt = at;

    public int Days(DateTime startsAt, DateTime now)
    {
        var end = ReturnedAt ?? now;
        var days = (int)Math.Ceiling((end - startsAt).TotalDays);
        return Math.Max(1, days);
    }

    public decimal Charge(DateTime startsAt, DateTime now) => DailyPrice * Days(startsAt, now);
}

public class RentalPayment
{
    public Guid Id { get; private set; }
    public Guid RentalId { get; private set; }
    public Rental? Rental { get; private set; }
    public decimal Amount { get; private set; }
    public string Kind { get; private set; }
    public DateTime PaidAt { get; private set; }
    public UserId RecordedBy { get; private set; }
    public string? Note { get; private set; }

    private RentalPayment(Guid id, Guid rentalId, decimal amount, string kind, DateTime paidAt, UserId recordedBy,
        string? note)
    {
        Id = id;
        RentalId = rentalId;
        Amount = amount;
        Kind = kind;
        PaidAt = paidAt;
        RecordedBy = recordedBy;
        Note = note;
    }

    public static RentalPayment New(Guid rentalId, decimal amount, string kind, DateTime paidAt, UserId recordedBy,
        string? note) => new(Guid.NewGuid(), rentalId, amount, kind, paidAt, recordedBy, note);
}
