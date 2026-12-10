namespace Application.Common.Settings;

public class BackgroundJobsSettings
{
    public const string SectionName = "BackgroundJobs";

    /// <summary>
    /// <c>true</c> (типово) — фонові завдання (нагадування, розсилка, очищення журналу) працюють
    /// усередині API, як раніше. <c>false</c> — їх виконують окремі сервіси (docker compose).
    /// </summary>
    public bool InProcess { get; init; } = true;
}
