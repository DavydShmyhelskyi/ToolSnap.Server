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

    /// <summary>Не більше стількох одночасних викликів Gemini в одному процесі.</summary>
    public int MaxConcurrency { get; init; } = 2;

    /// <summary>Пауза між перевірками черги, с.</summary>
    public int PollSeconds { get; init; } = 1;

    /// <summary>
    /// Як часто обробник, поки чекає Gemini, перевіряє, чи завдання не скасовано власником, с.
    /// Скасоване — запит до Gemini переривається.
    /// </summary>
    public int HeartbeatSeconds { get; init; } = 5;

    /// <summary>Скільки завдання належить одному процесу (оренда), хв.</summary>
    public int LeaseMinutes { get; init; } = 3;

    /// <summary>Версія промпта: входить у ключ кешу, щоб нова версія не брала старих результатів.</summary>
    public int PromptVersion { get; init; } = 1;
}
