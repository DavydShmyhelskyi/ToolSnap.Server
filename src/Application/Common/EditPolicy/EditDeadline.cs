using Domain.Models.EditPolicy;

namespace Application.Common.EditPolicy;

public static class EditDeadline
{
    /// <summary>
    /// Остання мить, коли працівник ще може редагувати подію: раніша з двох меж —
    /// «N днів від дати події» та «закриття періоду» (N-й робочий день наступного місяця).
    /// </summary>
    public static DateTime For(DateTime eventUtc, CompanyEditPolicy policy, TimeZoneInfo zone)
    {
        var day = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(eventUtc, DateTimeKind.Utc), zone).Date;

        var byDays = day.AddDays(policy.MaxDays + 1).AddSeconds(-1);

        var close = new DateTime(day.Year, day.Month, 1).AddMonths(1);
        var working = 0;
        while (true)
        {
            if (close.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && ++working >= policy.CloseWorkingDay)
                break;
            close = close.AddDays(1);
        }

        close = close.AddHours(policy.CloseHour);

        var local = byDays < close ? byDays : close;
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), zone);
    }
}
