using FluentValidation;

namespace Application.Common;

/// <summary>
/// Вимоги до нового пароля: однакові для реєстрації та зміни. На вхід не поширюються —
/// паролі, задані раніше, лишаються чинними.
/// </summary>
public static class PasswordRules
{
    public static IRuleBuilderOptions<T, string> StrongPassword<T>(this IRuleBuilder<T, string> rule) => rule
        .MinimumLength(8).WithMessage("Password must be at least 8 characters long.")
        // BCrypt порівнює лише перші 72 байти: довший хвіст нічого б не захищав.
        .Must(value => value is null || System.Text.Encoding.UTF8.GetByteCount(value) <= 72)
        .WithMessage("Password must be at most 72 bytes long.")
        .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
        .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
        .Matches("[0-9]").WithMessage("Password must contain at least one number.");
}
