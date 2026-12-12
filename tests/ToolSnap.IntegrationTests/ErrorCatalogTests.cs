using System.Text.Json;
using System.Text.RegularExpressions;
using Application.Common.Localization;
using Xunit;

namespace ToolSnap.IntegrationTests;

/// <summary>
/// Кожен текст відмови сервера є в каталозі, а кожен код — у списку, за яким тести панелі
/// й застосунку вимагають переклади uk та en.
/// </summary>
public partial class ErrorCatalogTests
{
    /// <summary>Тексти українською, які не є відмовами: назви пристроїв, сповіщення, слова всередині повідомлень.</summary>
    private static readonly HashSet<string> NotRefusals =
    [
        "Невідомий браузер", "{browser} · {system}", "ДТП", "Репорт про пошкодження відхилено",
        "Репорт про пошкодження підтверджено", "До сплати: {report.Amount:0.00} грн", "Вам нічого сплачувати не треба.",
        "спереду", "ззаду", "зліва", "справа", "панель з пробігом чи мотогодинами", "так", "ні",
        "Компанія {request.FullName.Trim()} ({Guid.NewGuid().ToString(\"N\")[..6]})",
        "Бракує фото: {string.Join(\", \", missing)}."
    ];

    private static readonly string[] Scope =
    [
        "Api/Controllers", "Api/Security", "Api/Filters", "Api/Modules/Errors", "Api/Modules/Validators",
        "Api/Services", "Application/Entities", "Infrastructure/Services"
    ];

    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src", "Api")))
            directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Не знайдено корінь репозиторію.");
    }

    private static IEnumerable<(string Where, string Text)> Refusals()
    {
        var files = Scope.SelectMany(folder =>
            Directory.EnumerateFiles(Path.Combine(Root, "src", folder), "*.cs", SearchOption.AllDirectories));
        foreach (var file in files)
        {
            var name = Path.GetFileName(file);
            // Дії з телефона названо для журналу, а не як відмови; підказки колонок імпорту — довідка.
            var onlyExceptions = name == "ImportTypes.cs";
            foreach (var (line, number) in File.ReadLines(file).Select((line, i) => (line.Trim(), i + 1)))
            {
                if (line.StartsWith("//", StringComparison.Ordinal) || line.Contains(".Log", StringComparison.Ordinal)
                    || line.StartsWith("SyncActionTypes.", StringComparison.Ordinal)
                    || (onlyExceptions && !line.Contains("ImportException(", StringComparison.Ordinal)))
                    continue;
                foreach (Match literal in Literal().Matches(line))
                {
                    var text = literal.Groups["text"].Value.Replace("\\\"", "\"");
                    if (Cyrillic().IsMatch(text) && !NotRefusals.Contains(text))
                        yield return ($"{name}:{number}", text);
                }
            }
        }
    }

    [Fact]
    public void Every_refusal_text_in_the_server_is_in_the_catalog()
    {
        var unknown = Refusals()
            .Where(r => ErrorCodes.OfMessage(Hole().Replace(r.Text, "1")) is null)
            .Select(r => $"{r.Where} {r.Text}")
            .ToList();

        Assert.True(unknown.Count == 0, "Додайте в ErrorCatalog і словники клієнтів:\n" + string.Join('\n', unknown));
    }

    [Fact]
    public void Every_code_is_in_the_list_the_clients_translate()
    {
        var listed = JsonSerializer
            .Deserialize<List<string>>(File.ReadAllText(Path.Combine(Root, "docs", "error-codes.json")))!
            .ToHashSet();
        var types = typeof(Application.Entities.Sync.SyncActionExecutor).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(Exception).IsAssignableFrom(t))
            // Ці несуть готовий текст із каталогу, тож код визначається за текстом.
            .Where(t => t.Name is not ("RuleViolationException" or "ImportException" or "ImportRequestException"
                or "LoginTakenException" or "LoginRequiredException" or "AdminLoginForbiddenException"))
            .Where(t => t.GetNestedTypes().Length == 0 && !typeof(Application.Entities.Sync.SyncActionExecutor)
                .Assembly.GetTypes().Any(other => other.BaseType == t && t.Name != "RecordNotFoundException"))
            .Select(ErrorCodes.OfType);

        var missing = ErrorCatalog.Messages.Select(m => m.Code).Concat(types)
            .Distinct().Where(code => !listed.Contains(code)).Order().ToList();

        Assert.True(missing.Count == 0, "Немає в docs/error-codes.json: " + string.Join(", ", missing));
    }

    [Theory]
    [InlineData("Кличка — до 40 символів, пояснення — до 200.", "nickname_too_long", "max", "40")]
    [InlineData("Інструмент AB-1 уже в іншій оренді.", "rental_tool_in_rental", "serial", "AB-1")]
    [InlineData("Бракує фото: спереду, панель з пробігом чи мотогодинами.", "photo_missing_sides", "list", "front, dashboard")]
    public void Parameters_are_returned_apart_from_the_text(string message, string code, string name, string value)
    {
        var refusal = ErrorCodes.OfMessage(message);

        Assert.Equal(code, refusal?.Code);
        Assert.Equal(value, refusal!.Params[name]);
    }

    [GeneratedRegex("\\$?\"(?<text>(?:\\{(?:[^{}\"]|\"(?:[^\"\\\\]|\\\\.)*\")*\\}|[^\"\\\\{]|\\\\.|\\{)*)\"")]
    private static partial Regex Literal();

    [GeneratedRegex("\\{[^{}]*\\}")]
    private static partial Regex Hole();

    [GeneratedRegex("[А-Яа-яІіЇїЄєҐґ]")]
    private static partial Regex Cyrillic();
}
