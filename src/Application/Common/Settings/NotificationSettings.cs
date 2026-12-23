using System.Globalization;

namespace Application.Common.Settings;

/// <summary>Як показувати час у текстах сповіщень.</summary>
public class NotificationSettings
{
    public const string SectionName = "Notifications";

    /// <summary>
    /// Часовий пояс, у якому показується час у сповіщеннях (ідентифікатор IANA). Окремого
    /// поясу користувача чи компанії в базі немає, тому він один для всієї системи.
    /// </summary>
    public string TimeZone { get; init; } = "Europe/Kyiv";

    /// <summary>
    /// Скільки днів пристрій може не підтверджувати сесію (оновлення токена), перш ніж
    /// push на нього припиняється, а запис видаляється. Телефон зареєструється знову,
    /// щойно застосунок відкриють.
    /// </summary>
    public int DeviceStaleDays { get; init; } = 30;

    public TimeSpan DeviceStaleAfter => TimeSpan.FromDays(Math.Max(1, DeviceStaleDays));
}

/// <summary>
/// Дати й час у текстах сповіщень: український формат «09.12.2026 20:30» у налаштованому
/// часовому поясі, незалежно від культури сервера.
/// </summary>
public static class NotificationTime
{
    private static readonly CultureInfo Ukrainian = CultureInfo.GetCultureInfo("uk-UA");

    /// <summary>
    /// Знаходить пояс за ідентифікатором. Старі бази поясів знають Київ лише як
    /// «Europe/Kiev» або (Windows) «FLE Standard Time»; невідомий пояс — UTC.
    /// </summary>
    public static TimeZoneInfo Resolve(string? id)
    {
        var candidates = string.IsNullOrWhiteSpace(id)
            ? []
            : id is "Europe/Kyiv" or "Europe/Kiev"
                ? new[] { "Europe/Kyiv", "Europe/Kiev", "FLE Standard Time" }
                : new[] { id };

        foreach (var candidate in candidates)
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(candidate, out var zone))
                return zone;
        }

        return TimeZoneInfo.Utc;
    }

    /// <summary>«09.12.2026 20:30» — дата й час у поясі <paramref name="zone"/>.</summary>
    public static string FormatDateTime(DateTime utc, TimeZoneInfo zone)
        => Local(utc, zone).ToString("dd.MM.yyyy HH:mm", Ukrainian);

    /// <summary>«09.12.2026» — дата в поясі <paramref name="zone"/>.</summary>
    public static string FormatDate(DateTime utc, TimeZoneInfo zone)
        => Local(utc, zone).ToString("dd.MM.yyyy", Ukrainian);

    /// <summary>Місцева дата, на яку припадає мить <paramref name="utc"/>.</summary>
    public static DateOnly DayOf(DateTime utc, TimeZoneInfo zone) => DateOnly.FromDateTime(Local(utc, zone));

    /// <summary>Мить (UTC), коли починається місцева дата; доба в дні переведення годинника триває 23 чи 25 годин.</summary>
    public static DateTime StartOf(DateOnly day, TimeZoneInfo zone)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        // У деяких поясах годинник переводять саме опівночі: тоді доба починається на годину пізніше.
        return TimeZoneInfo.ConvertTimeToUtc(zone.IsInvalidTime(midnight) ? midnight.AddHours(1) : midnight, zone);
    }

    // У базі час зберігається в UTC; значення без позначки теж вважаємо UTC.
    private static DateTime Local(DateTime utc, TimeZoneInfo zone)
        => TimeZoneInfo.ConvertTimeFromUtc(
            utc.Kind == DateTimeKind.Local ? utc.ToUniversalTime() : DateTime.SpecifyKind(utc, DateTimeKind.Utc),
            zone);
}
