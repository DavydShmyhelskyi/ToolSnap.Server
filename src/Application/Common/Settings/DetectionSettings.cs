namespace Application.Common.Settings;

/// <summary>Черга розпізнавання (docs/services.md, крок 5).</summary>
public class DetectionSettings
{
    public const string SectionName = "Detection";

    /// <summary>
    /// Скільки секунд <c>POST detect</c> чекає результату для сумісності з наявним застосунком:
    /// встигло — 200 у старому форматі, ні — 202 з <c>jobId</c>. Менше за типовий таймаут проксі (60 с).
    /// </summary>
    public int WaitSeconds { get; init; } = 50;

    /// <summary>Типовий денний ліміт розпізнавань на компанію, поки його не змінив appdeveloper.</summary>
    public int DefaultDailyLimit { get; init; } = 50;

    /// <summary>
    /// Не більше стількох завдань (викликів Gemini) одночасно в одному процесі (API в режимі
    /// <c>BackgroundJobs:InProcess</c> чи сервіс розпізнавання). 1–32.
    /// </summary>
    public int MaxConcurrency { get; init; } = 4;

    /// <summary>
    /// Не більше стількох завдань однієї компанії в обробці одночасно — на всі процеси разом, щоб
    /// одна компанія не зайняла всі місця. 1–32; більше за <see cref="MaxConcurrency"/> не діє.
    /// </summary>
    public int MaxConcurrencyPerCompany { get; init; } = 2;

    /// <summary>Пауза між перевірками черги, с.</summary>
    public int PollSeconds { get; init; } = 1;

    /// <summary>
    /// Як часто обробник, поки працює над завданням, подовжує оренду (heartbeat) і перевіряє, чи
    /// завдання не скасовано власником, с. Скасоване — запит до Gemini переривається. 1–60 і
    /// щонайменше вдвічі менше за оренду.
    /// </summary>
    public int HeartbeatSeconds { get; init; } = 5;

    /// <summary>
    /// Оренда завдання, хв (1–60): поки обробник живий, heartbeat її подовжує; зупинився без
    /// звільнення — завдання підбере інший обробник після цього строку.
    /// </summary>
    public int LeaseMinutes { get; init; } = 3;

    /// <summary>Версія промпта: входить у ключ кешу, щоб нова версія не брала старих результатів.</summary>
    public int PromptVersion { get; init; } = 1;

    /// <summary>Скільки завдань однієї компанії реально діє: не більше за <see cref="MaxConcurrency"/>.</summary>
    public int EffectivePerCompany => Math.Min(MaxConcurrencyPerCompany, MaxConcurrency);

    /// <returns>Текст помилки налаштувань або <c>null</c>, якщо все гаразд.</returns>
    public string? Validate()
    {
        if (MaxConcurrency is < 1 or > 32)
            return $"Detection:MaxConcurrency має бути від 1 до 32 (зараз {MaxConcurrency}).";
        if (MaxConcurrencyPerCompany is < 1 or > 32)
            return $"Detection:MaxConcurrencyPerCompany має бути від 1 до 32 (зараз {MaxConcurrencyPerCompany}).";
        if (PollSeconds is < 1 or > 60)
            return $"Detection:PollSeconds має бути від 1 до 60 (зараз {PollSeconds}).";
        if (LeaseMinutes is < 1 or > 60)
            return $"Detection:LeaseMinutes має бути від 1 до 60 (зараз {LeaseMinutes}).";
        if (HeartbeatSeconds < 1 || HeartbeatSeconds > 60 || HeartbeatSeconds * 2 > LeaseMinutes * 60)
            return $"Detection:HeartbeatSeconds має бути від 1 до 60 і не більше половини оренди (зараз {HeartbeatSeconds}).";
        return null;
    }
}
