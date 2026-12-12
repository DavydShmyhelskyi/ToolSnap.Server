namespace Application.Common.Settings;

public class FileStorageSettings
{
    public const string SectionName = "FileStorage";

    /// <summary>
    /// Тека з файлами (фото, квитанції). Відносний шлях рахується від робочої теки процесу;
    /// у контейнерах — абсолютний шлях спільного тому. Типово <c>uploads</c>, як і раніше.
    /// </summary>
    public string Root { get; init; } = "uploads";
}
