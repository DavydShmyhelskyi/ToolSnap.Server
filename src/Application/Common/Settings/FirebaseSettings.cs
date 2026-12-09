namespace Application.Common.Settings;

public class FirebaseSettings
{
    public const string SectionName = "Firebase";

    /// <summary>
    /// Файл ключа сервісного акаунта Firebase. Лежить поза репозиторієм; шлях задають у
    /// User Secrets чи змінній середовища. Порожньо — береться GOOGLE_APPLICATION_CREDENTIALS.
    /// </summary>
    public string? ServiceAccountPath { get; init; }
}
