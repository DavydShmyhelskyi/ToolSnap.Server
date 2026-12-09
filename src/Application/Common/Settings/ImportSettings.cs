namespace Application.Common.Settings;

public class ImportSettings
{
    public const string SectionName = "Import";

    /// <summary>Скільки рядків даних приймає один імпорт.</summary>
    public int MaxRows { get; init; } = 2000;

    /// <summary>Найбільший файл .xlsx у мегабайтах (перевіряє панель; сервер обмежує тіло запиту).</summary>
    public int MaxFileMegabytes { get; init; } = 5;
}
