using Domain.Models.Locations;
using Domain.Models.Users;

namespace Domain.Models.WorkTime;

public static class WorkShiftSources
{
    public const string Phone = "phone";
    public const string Admin = "admin";

    /// <summary>Додана працівником вручну.</summary>
    public const string Manual = "manual";
}

/// <summary>
/// Робоча зміна працівника на об'єкті. Компанія виводиться через користувача, власного
/// <c>company_id</c> немає (3НФ, як у видачах інструменту).
/// </summary>
public class WorkShift
{
    /// <summary>Довше за це відкрита зміна потребує уваги адміністратора; сама не закривається.</summary>
    public static readonly TimeSpan ReviewAfter = TimeSpan.FromHours(16);

    public Guid Id { get; private set; }
    public UserId UserId { get; private set; }
    public User? User { get; private set; }
    public LocationId LocationId { get; private set; }
    public Location? Location { get; private set; }

    public DateTime StartedAt { get; private set; }
    public DateTime? EndedAt { get; private set; }

    /// <summary>Координати лише в мить позначки — фонового стеження немає.</summary>
    public double? StartLatitude { get; private set; }
    public double? StartLongitude { get; private set; }
    public double? EndLatitude { get; private set; }
    public double? EndLongitude { get; private set; }

    /// <summary>Хто відкрив зміну: телефон працівника чи адміністратор.</summary>
    public string Source { get; private set; }

    public string? Note { get; private set; }
    public DateTime CreatedAt { get; private set; }

    /// <summary>Коли востаннє змінювали вже записаний час.</summary>
    public DateTime? EditedAt { get; private set; }

    public ICollection<WorkBreak> Breaks { get; private set; } = [];

    private WorkShift(Guid id, UserId userId, LocationId locationId, DateTime startedAt,
        double? startLatitude, double? startLongitude, string source, string? note)
    {
        Id = id;
        UserId = userId;
        LocationId = locationId;
        StartedAt = startedAt;
        StartLatitude = startLatitude;
        StartLongitude = startLongitude;
        Source = source;
        Note = note;
        CreatedAt = DateTime.UtcNow;
    }

    public static WorkShift Start(UserId userId, LocationId locationId, DateTime at,
        double? latitude, double? longitude, string source, string? note) =>
        new(Guid.NewGuid(), userId, locationId, at, latitude, longitude, source, note);

    public bool IsOpen => EndedAt is null;

    public WorkBreak? OpenBreak => Breaks.FirstOrDefault(b => b.EndedAt is null);

    public bool NeedsReview(DateTime now) => IsOpen && now - StartedAt > ReviewAfter;

    public void End(DateTime at, double? latitude, double? longitude)
    {
        // Незакрита перерва закінчується разом зі зміною.
        OpenBreak?.End(at);
        EndedAt = at;
        EndLatitude = latitude;
        EndLongitude = longitude;
    }

    public WorkBreak StartBreak(DateTime at)
    {
        var item = WorkBreak.New(Id, at);
        Breaks.Add(item);
        return item;
    }

    /// <summary>Виправлення часу адміністратором; слід лишається в журналі.</summary>
    public WorkShiftEdit Correct(DateTime startedAt, DateTime? endedAt, UserId editedBy, string reason)
    {
        var edit = WorkShiftEdit.New(Id, editedBy, StartedAt, EndedAt, startedAt, endedAt, reason);
        StartedAt = startedAt;
        EditedAt = DateTime.UtcNow;
        if (endedAt is { } end && IsOpen)
            OpenBreak?.End(end);
        EndedAt = endedAt;
        return edit;
    }

    /// <summary>Замінює перерви тими, що вказав працівник.</summary>
    public void ReplaceBreaks(IEnumerable<(DateTime Start, DateTime End)> breaks)
    {
        Breaks = breaks.Select(b =>
        {
            var item = WorkBreak.New(Id, b.Start);
            item.End(b.End);
            return item;
        }).ToList();
    }

    /// <summary>Відпрацьовано: від початку до кінця (або до <paramref name="now"/>) мінус перерви.</summary>
    public TimeSpan Worked(DateTime now)
    {
        var end = EndedAt ?? now;
        var total = end - StartedAt;
        foreach (var item in Breaks)
        {
            var from = item.StartedAt < StartedAt ? StartedAt : item.StartedAt;
            var to = item.EndedAt ?? end;
            if (to > end) to = end;
            if (to > from) total -= to - from;
        }

        return total < TimeSpan.Zero ? TimeSpan.Zero : total;
    }
}

public class WorkBreak
{
    public Guid Id { get; private set; }
    public Guid ShiftId { get; private set; }
    public WorkShift? Shift { get; private set; }
    public DateTime StartedAt { get; private set; }
    public DateTime? EndedAt { get; private set; }

    private WorkBreak(Guid id, Guid shiftId, DateTime startedAt)
    {
        Id = id;
        ShiftId = shiftId;
        StartedAt = startedAt;
    }

    public static WorkBreak New(Guid shiftId, DateTime at) => new(Guid.NewGuid(), shiftId, at);

    public void End(DateTime at) => EndedAt = at < StartedAt ? StartedAt : at;
}

/// <summary>Журнал виправлень зміни: хто, коли, що було, що стало й чому.</summary>
public class WorkShiftEdit
{
    public Guid Id { get; private set; }
    public Guid ShiftId { get; private set; }
    public WorkShift? Shift { get; private set; }
    public UserId EditedBy { get; private set; }
    public User? Editor { get; private set; }
    public DateTime EditedAt { get; private set; }
    public DateTime OldStartedAt { get; private set; }
    public DateTime? OldEndedAt { get; private set; }
    public DateTime NewStartedAt { get; private set; }
    public DateTime? NewEndedAt { get; private set; }
    public string Reason { get; private set; }

    /// <summary>Відпрацьовано до й після правки, хвилини.</summary>
    public int? OldWorkedMinutes { get; private set; }

    public int? NewWorkedMinutes { get; private set; }

    public void Measure(int oldMinutes, int newMinutes) =>
        (OldWorkedMinutes, NewWorkedMinutes) = (oldMinutes, newMinutes);

    private WorkShiftEdit(Guid id, Guid shiftId, UserId editedBy, DateTime editedAt,
        DateTime oldStartedAt, DateTime? oldEndedAt, DateTime newStartedAt, DateTime? newEndedAt, string reason)
    {
        Id = id;
        ShiftId = shiftId;
        EditedBy = editedBy;
        EditedAt = editedAt;
        OldStartedAt = oldStartedAt;
        OldEndedAt = oldEndedAt;
        NewStartedAt = newStartedAt;
        NewEndedAt = newEndedAt;
        Reason = reason;
    }

    public static WorkShiftEdit New(Guid shiftId, UserId editedBy, DateTime oldStartedAt, DateTime? oldEndedAt,
        DateTime newStartedAt, DateTime? newEndedAt, string reason) =>
        new(Guid.NewGuid(), shiftId, editedBy, DateTime.UtcNow, oldStartedAt, oldEndedAt, newStartedAt,
            newEndedAt, reason);
}
