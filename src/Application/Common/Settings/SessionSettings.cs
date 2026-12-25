namespace Application.Common.Settings;

public class SessionSettings
{
    public const string SectionName = "Sessions";

    /// <summary>Телефон: строк продовжується з кожним оновленням токена.</summary>
    public int MobileDays { get; init; } = 60;

    /// <summary>Адмін-панель: стільки від входу, без продовження.</summary>
    public int AdminHours { get; init; } = 12;

    /// <summary>
    /// Скільки ще приймається попередній токен після заміни. На об'єкті зі слабким зв'язком відповідь губиться, і телефон
    /// повторює запит аж після тайм-ауту: коротший строк змушував працівника входити паролем.
    /// </summary>
    public int RotationGraceSeconds { get; init; } = 120;

    /// <summary>Шлях cookie з токеном адмін-панелі — такий, яким його бачить браузер.</summary>
    public string CookiePath { get; init; } = "/auth";
}
