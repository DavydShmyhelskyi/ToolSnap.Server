namespace Domain.Models.Localization;

public static class LanguageCodes
{
    public const string Ukrainian = "uk";
    public const string English = "en";

    /// <summary>Мови з вбудованими словниками в клієнтах.</summary>
    public static readonly IReadOnlyList<string> All = [Ukrainian, English];
}

/// <summary>Мова інтерфейсу.</summary>
public class Language
{
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
}

/// <summary>
/// Переклад, доданий розробником: перекриває вбудований рядок клієнта з тим самим ключем.
/// </summary>
public class Translation
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string LanguageCode { get; init; }
    public required string Key { get; init; }
    public required string Value { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
