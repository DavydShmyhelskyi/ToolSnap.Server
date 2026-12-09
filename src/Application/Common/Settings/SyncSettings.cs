namespace Application.Common.Settings;

public class SyncSettings
{
    public const string SectionName = "Sync";

    /// <summary>Скільки днів зберігати журнал змін (не менше строку офлайну телефона).</summary>
    public int JournalRetentionDays { get; init; } = 62;
}
