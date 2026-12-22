using FluentValidation;

namespace Application.Common;

/// <summary>
/// Вимоги до нового пароля: однакові для реєстрації та зміни. На вхід не поширюються —
/// паролі, задані раніше, лишаються чинними.
/// </summary>
public static class PasswordRules
{
    public static IRuleBuilderOptions<T, string> StrongPassword<T>(this IRuleBuilder<T, string> rule) => rule
        .MinimumLength(6).WithMessage("Password must be at least 6 characters long.")
        .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
        .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
        .Matches("[0-9]").WithMessage("Password must contain at least one number.");
}
