using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Domain.Models.Users;

public enum LoginKind
{
    Email,
    Phone,
    Username
}

/// <summary>
/// Чим можна увійти: email, телефон або ім'я користувача. Формати не перетинаються
/// (email має «@», ім'я починається з літери, телефон — з «+» чи цифри), тому з
/// одного поля входу видно, що саме ввели.
/// </summary>
public static partial class Logins
{
    [GeneratedRegex("^[a-z][a-z0-9._-]{2,31}$")]
    private static partial Regex UsernamePattern();

    [GeneratedRegex(@"[\s\-().]")]
    private static partial Regex PhoneSeparators();

    [GeneratedRegex(@"^\+[0-9]{9,15}$")]
    private static partial Regex InternationalPhone();

    public static string NormalizeUsername(string username) => username.Trim().ToLowerInvariant();

    public static bool IsValidUsername(string username) => UsernamePattern().IsMatch(NormalizeUsername(username));

    /// <summary>
    /// Номер у вигляді +380671234567; <c>null</c> — це не телефон. Місцевий запис
    /// 0671234567 і 380671234567 дають той самий номер.
    /// </summary>
    public static string? NormalizePhone(string phone)
    {
        var digits = PhoneSeparators().Replace(phone.Trim(), string.Empty);

        if (digits.Length == 10 && digits[0] == '0') digits = "+38" + digits;
        else if (digits.Length == 12 && digits.StartsWith("380")) digits = "+" + digits;

        return InternationalPhone().IsMatch(digits) ? digits : null;
    }

    /// <summary>Тимчасовий пароль без схожих знаків (0/O, 1/l/I): його диктують людині.</summary>
    public static string TemporaryPassword() =>
        RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyz", 6)
        + RandomNumberGenerator.GetString("23456789", 4);
}
