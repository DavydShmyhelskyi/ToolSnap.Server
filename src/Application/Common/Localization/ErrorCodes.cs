using System.Text.RegularExpressions;

namespace Application.Common.Localization;

/// <summary>Стабільний код помилки з параметрами: текст мовою користувача підставляє клієнт.</summary>
public record ErrorCode(string Code, IReadOnlyDictionary<string, string> Params);

public static partial class ErrorCodes
{
    private static readonly IReadOnlyDictionary<string, string> Empty = new Dictionary<string, string>();

    /// <summary>Відмови з однаковим типом винятку розрізняються за відомим текстом.</summary>
    private static readonly IReadOnlyDictionary<string, string> ByMessage = new Dictionary<string, string>
    {
        ["Додайте фото: без нього дію не приймаємо."] = "photo_required",
        ["Ці фото зробив інший користувач."] = "photo_foreign",
        ["Ці фото вже використані для іншої дії."] = "photo_used",
        ["Введіть пробіг або мотогодини."] = "usage_required",
        ["Пробіг і мотогодини не можуть бути від'ємними."] = "usage_negative",
        ["Клієнта не знайдено."] = "renter_not_found",
        ["Інструмент уже в іншій оренді."] = "tool_already_rented",
        ["Оренду не знайдено."] = "rental_not_found",
        ["Оренду вже закрито."] = "rental_closed",
        ["Спершу прийміть увесь інструмент."] = "rental_not_returned"
    };

    [GeneratedRegex("^Бракує фото: (?<list>.+)\\.$")]
    private static partial Regex MissingPhotos();

    public static ErrorCode Of(Exception error)
    {
        if (ByMessage.TryGetValue(error.Message, out var code))
            return new ErrorCode(code, Empty);
        if (MissingPhotos().Match(error.Message) is { Success: true } missing)
            return new ErrorCode("photo_missing_sides",
                new Dictionary<string, string> { ["list"] = missing.Groups["list"].Value });

        var name = error.GetType().Name;
        if (name.EndsWith("Exception", StringComparison.Ordinal))
            name = name[..^"Exception".Length];
        return new ErrorCode(Snake().Replace(name, "_$0").ToLowerInvariant(), Empty);
    }

    [GeneratedRegex("(?<!^)[A-Z]")]
    private static partial Regex Snake();
}
