using System.Net;

namespace Application.Common.Localization;

/// <summary>Листи й сторінка підтвердження мовою користувача.</summary>
public static class EmailTexts
{
    /// <summary>
    /// Ім'я людина вписує сама, а лист іде на ще не підтверджену, можливо, чужу адресу: абзаців і
    /// посилань через нього не передати.
    /// </summary>
    private static string Greeting(string hello, string name)
    {
        var line = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length is 0 or > 60 || line.Contains('/') || line.Contains("www.", StringComparison.OrdinalIgnoreCase)
            ? $"{hello}."
            : $"{hello}, {line}.";
    }

    public static (string Subject, string Body) Confirm(string? language, string name, string link, int minutes) =>
        NotificationTexts.IsEnglish(language)
            ? ("ToolSnap: confirm your new email",
                $"{Greeting("Hello", name)}\n\nTo make this address your ToolSnap email, open the link and confirm:\n{link}\n\n" +
                $"The link works once, for {minutes} minutes. If you did not ask for this, ignore the message.")
            : ("ToolSnap: підтвердьте нову пошту",
                $"{Greeting("Вітаємо", name)}\n\nЩоб ця адреса стала вашою поштою в ToolSnap, відкрийте посилання й підтвердьте:\n{link}\n\n" +
                $"Посилання діє один раз, {minutes} хв. Якщо ви цього не просили, не робіть нічого.");

    public static (string Subject, string Body) OldAddressNotice(string? language, string name, string newEmail) =>
        NotificationTexts.IsEnglish(language)
            ? ("ToolSnap: email change requested",
                $"{Greeting("Hello", name)}\n\nA change of your ToolSnap email to {newEmail} was requested. " +
                "This address stays in effect until the new one is confirmed.\n" +
                "If it was not you, change your password: the link in the other message will stop working.")
            : ("ToolSnap: запит на зміну пошти",
                $"{Greeting("Вітаємо", name)}\n\nНадійшов запит змінити вашу пошту в ToolSnap на {newEmail}. " +
                "Доки нову не підтверджено, діє ця адреса.\n" +
                "Якщо це не ви, змініть пароль: посилання з другого листа перестане діяти.");

    /// <summary>
    /// Сторінка за посиланням із листа. Пошту змінює лише кнопка (POST): поштові сканери
    /// відкривають посилання самі й не мають підтверджувати за людину.
    /// </summary>
    public static string ConfirmPage(string? language, string token)
    {
        var english = NotificationTexts.IsEnglish(language);
        return Page(english, english ? "Confirm your new email" : "Підтвердьте нову пошту",
            $"""
             <p>{(english ? "Press the button to start using the new address." : "Натисніть кнопку, щоб почала діяти нова адреса.")}</p>
             <form method="post" action="confirm">
             <input type="hidden" name="token" value="{WebUtility.HtmlEncode(token)}">
             <button type="submit">{(english ? "Confirm" : "Підтвердити")}</button>
             </form>
             """);
    }

    public static string ResultPage(string? language, bool changed)
    {
        var english = NotificationTexts.IsEnglish(language);
        return changed
            ? Page(english, english ? "Email changed" : "Пошту змінено",
                $"<p>{(english ? "You can close this page." : "Цю сторінку можна закрити.")}</p>")
            : Page(english, english ? "The link no longer works" : "Посилання вже не діє",
                $"<p>{(english ? "It was used, cancelled or has expired. Request the change again in your profile." : "Його вже використано, скасовано або минув строк. Запросіть зміну ще раз у профілі.")}</p>");
    }

    private static string Page(bool english, string title, string content) =>
        $$"""
          <!doctype html>
          <html lang="{{(english ? "en" : "uk")}}">
          <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
          <meta name="referrer" content="no-referrer"><title>ToolSnap — {{title}}</title>
          <style>body{font-family:system-ui,sans-serif;margin:0;min-height:100vh;display:grid;place-items:center;background:#eef2f7;color:#0c1a4b}
          main{background:#fff;border-radius:14px;padding:32px;max-width:420px;margin:16px;box-shadow:0 8px 30px rgba(12,26,75,.12)}
          button{background:#1d4ed8;color:#fff;border:0;border-radius:10px;padding:12px 24px;font:inherit;font-weight:700;cursor:pointer}</style></head>
          <body><main><h1>{{title}}</h1>{{content}}</main></body></html>
          """;
}
