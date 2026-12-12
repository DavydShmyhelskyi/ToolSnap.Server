using System.Text.RegularExpressions;

namespace Application.Common.Localization;

/// <summary>Стабільний код помилки з параметрами: текст мовою користувача підставляє клієнт.</summary>
public record ErrorCode(string Code, IReadOnlyDictionary<string, string> Params);

public static partial class ErrorCodes
{
    public const string ValidationFailed = "validation_failed";
    public const string Unexpected = "unexpected";

    private static readonly IReadOnlyDictionary<string, string> Empty = new Dictionary<string, string>();

    /// <summary>Фото, яких бракує, сервер називає словами; клієнтові йдуть ключі сторін.</summary>
    private static readonly IReadOnlyDictionary<string, string> Sides = new Dictionary<string, string>
    {
        ["спереду"] = "front",
        ["ззаду"] = "back",
        ["зліва"] = "left",
        ["справа"] = "right",
        ["панель з пробігом чи мотогодинами"] = "dashboard"
    };

    private static readonly IReadOnlyDictionary<string, string> Exact = ErrorCatalog.Messages
        .Where(m => !m.Template.Contains('{'))
        .ToDictionary(m => m.Template, m => m.Code);

    /// <summary>Шаблони з параметрами; спершу ті, де більше сталого тексту.</summary>
    private static readonly IReadOnlyList<(string Code, Regex Pattern)> Templates = ErrorCatalog.Messages
        .Where(m => m.Template.Contains('{'))
        .OrderByDescending(m => Placeholder().Replace(m.Template, "").Length)
        .Select(m => (m.Code, new Regex(
            "^" + Placeholder().Replace(Regex.Escape(m.Template).Replace("\\{", "{").Replace("\\}", "}"),
                "(?<$1>.+?)") + "$",
            RegexOptions.Singleline | RegexOptions.Compiled)))
        .ToList();

    /// <summary>Код відомого тексту відмови або <c>null</c>.</summary>
    public static ErrorCode? OfMessage(string message)
    {
        if (Exact.TryGetValue(message, out var exact))
            return new ErrorCode(exact, Empty);

        foreach (var (code, pattern) in Templates)
        {
            if (pattern.Match(message) is not { Success: true } match) continue;
            var values = pattern.GetGroupNames().Where(n => n != "0")
                .ToDictionary(n => n, n => match.Groups[n].Value);
            if (code == "photo_missing_sides")
                values["list"] = string.Join(", ",
                    values["list"].Split(", ").Select(side => Sides.GetValueOrDefault(side, side)));
            return new ErrorCode(code, values);
        }

        return null;
    }

    public static ErrorCode Of(Exception error) => OfMessage(error.Message) ?? new ErrorCode(OfType(error.GetType()), Empty);

    /// <summary>Код за назвою типу винятку: для відмов, текст яких не входить у каталог.</summary>
    public static string OfType(Type type)
    {
        var name = type.Name;
        if (name.StartsWith("Unhandled", StringComparison.Ordinal))
            return Unexpected;
        if (name.EndsWith("Exception", StringComparison.Ordinal))
            name = name[..^"Exception".Length];
        return Snake().Replace(name, "_$0").ToLowerInvariant();
    }

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex("(?<!^)[A-Z]")]
    private static partial Regex Snake();
}
