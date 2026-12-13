namespace Application.Common.Settings;

/// <summary>
/// Листи. Адресу скриньки й пароль застосунку тримають у User Secrets або змінних
/// середовища (docs/email.md), ніколи в appsettings.json.
/// </summary>
public class EmailSettings
{
    public const string SectionName = "Email";

    /// <summary><c>log</c> — лист пишеться в журнал і в теку; <c>smtp</c> — надсилається.</summary>
    public string Provider { get; init; } = "log";

    public string Host { get; init; } = "smtp.gmail.com";
    public int Port { get; init; } = 587;
    public bool EnableSsl { get; init; } = true;
    public string? User { get; init; }
    public string? Password { get; init; }

    /// <summary>Від кого; порожньо — <see cref="User"/>.</summary>
    public string? From { get; init; }

    /// <summary>Тека «тестової скриньки» постачальника <c>log</c>.</summary>
    public string OutboxDirectory { get; init; } = "mail-outbox";

    /// <summary>Зовнішня адреса API, з якої складаються посилання в листах.</summary>
    public string? PublicBaseUrl { get; init; }

    public int ChangeLinkMinutes { get; init; } = 60;
    public int ChangeRequestsPerHour { get; init; } = 3;

    public bool UsesSmtp => Provider.Equals("smtp", StringComparison.OrdinalIgnoreCase);
}
