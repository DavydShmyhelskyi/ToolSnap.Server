namespace Application.Common.Settings;

public class SessionSettings
{
    public const string SectionName = "Sessions";

    /// <summary>Телефон: строк продовжується з кожним оновленням токена.</summary>
    public int MobileDays { get; init; } = 60;

    /// <summary>Адмін-панель: стільки від входу, без продовження.</summary>
    public int AdminHours { get; init; } = 12;

    /// <summary>Скільки ще приймається попередній токен після заміни.</summary>
    public int RotationGraceSeconds { get; init; } = 30;

    /// <summary>Шлях cookie з токеном адмін-панелі — такий, яким його бачить браузер.</summary>
    public string CookiePath { get; init; } = "/auth";
}
