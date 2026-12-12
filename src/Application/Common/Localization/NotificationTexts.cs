namespace Application.Common.Localization;

/// <summary>Тексти push мовою отримувача. Невідома мова — українська.</summary>
public static class NotificationTexts
{
    public static bool IsEnglish(string? language) => language == "en";

    public static (string Title, string Body) DetectionReady(string? language) => IsEnglish(language)
        ? ("Recognition is ready", "Check the detected tools and confirm the action.")
        : ("Розпізнавання готове", "Перевірте знайдені інструменти й підтвердіть дію.");

    public static string DeveloperRequestTitle(string? language, bool urgent) => IsEnglish(language)
        ? urgent ? "Urgent request" : "New request to the developer"
        : urgent ? "Терміновий запит" : "Новий запит розробнику";

    public static string DeadlineTitle(string? language) =>
        IsEnglish(language) ? "Time to return the tool" : "Час повертати інструмент";

    public static string DeadlineBody(string? language, string due, string taken) => IsEnglish(language)
        ? $"Return by {due}. Issued {taken}."
        : $"Повернути до {due}. Видано {taken}.";
}
