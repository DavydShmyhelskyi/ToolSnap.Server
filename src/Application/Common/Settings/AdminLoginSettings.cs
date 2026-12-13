namespace Application.Common.Settings;

public class AdminLoginSettings
{
    public const string SectionName = "AdminLogin";

    /// <summary>
    /// Чи можна входити в панель паролем. Типово так; <c>false</c> лишає тільки вхід за кодом
    /// із застосунку. Від перебору захищають ліміт запитів і тимчасове блокування.
    /// </summary>
    public bool AllowPassword { get; init; }
}
