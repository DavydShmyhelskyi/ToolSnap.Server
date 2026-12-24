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

    public static (string Title, string Body) TransferNew(bool english, bool vehicle, string subject, string from) =>
        english
            ? (vehicle ? "A vehicle is being handed to you" : "A tool is being handed to you",
                $"{subject}. From: {from}.")
            : (vehicle ? "Вам передають техніку" : "Вам передають інструмент", $"{subject}. Від: {from}.");

    public static (string Title, string Body) TransferAnswer(bool english, bool accepted, string subject, string to) =>
        english
            ? (accepted ? "Handover accepted" : "Handover declined", $"{subject}. Recipient: {to}.")
            : (accepted ? "Передачу прийнято" : "Передачу відхилено", $"{subject}. Отримувач: {to}.");

    public static string CriticalDamageTitle(string? language, bool vehicle) => IsEnglish(language)
        ? vehicle ? "Critical vehicle fault" : "A tool is out of order"
        : vehicle ? "Критична несправність техніки" : "Інструмент не працює";

    public static (string Title, string Body) VehicleTakenOutOfService(
        string? language, bool repair, string plate, string taker, string? reason) => IsEnglish(language)
        ? (repair ? "A vehicle under repair was taken" : "A vehicle in maintenance was taken",
            $"{plate}. Taken by: {taker}." + (reason is null ? "" : $" Reason: {reason}"))
        : (repair ? "Узяли техніку, яка в ремонті" : "Узяли техніку, яка на ТО",
            $"{plate}. Узяв(-ла): {taker}." + (reason is null ? "" : $" Причина: {reason}"));

    public static string DeadlineTitle(string? language) =>
        IsEnglish(language) ? "Time to return the tool" : "Час повертати інструмент";

    public static string DeadlineBody(string? language, string due, string taken) => IsEnglish(language)
        ? $"Return by {due}. Issued {taken}."
        : $"Повернути до {due}. Видано {taken}.";
}
