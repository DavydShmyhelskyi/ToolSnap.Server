namespace Application.Common.Settings;

public class BackgroundJobsSettings
{
    public const string SectionName = "BackgroundJobs";

    /// <summary>
    /// <c>true</c> (типово) — доставка сповіщень (і з кроку 5 — розпізнавання) працює всередині
    /// API, як раніше. <c>false</c> — її виконують окремі сервіси (docker compose). Продюсери
    /// сповіщень і очищення журналу працюють в API завжди.
    /// </summary>
    public bool InProcess { get; init; } = true;
}
