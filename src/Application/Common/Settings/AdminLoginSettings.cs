namespace Application.Common.Settings;

public class AdminLoginSettings
{
    public const string SectionName = "AdminLogin";

    /// <summary>
    /// Чи можна входити в панель паролем. Типово лише в Development; на хостингу вхід — за
    /// кодом із застосунку.
    /// </summary>
    public bool AllowPassword { get; init; }
}
