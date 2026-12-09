using System.Globalization;

namespace Application.Entities.Imports;

/// <summary>Читання клітинок рядка й захист від формульних ін'єкцій та сміття.</summary>
public static class ImportCells
{
    public const int MaxLength = 500;

    private static readonly string[] Yes = ["так", "yes", "true", "1", "+"];
    private static readonly string[] No = ["ні", "no", "false", "0", "-"];

    /// <summary>
    /// Текст не може починатися з символів, які Excel вважає формулою (= + - @), табуляції
    /// чи повернення каретки; керівні символи та надто довгі значення теж відхиляються.
    /// </summary>
    public static string? CheckText(string value)
    {
        if (value.Length > MaxLength) return $"Значення довше за {MaxLength} символів.";
        if (value.Any(char.IsControl)) return "Значення містить керівні символи.";
        return value[0] is '=' or '+' or '-' or '@'
            ? "Значення не може починатися з «=», «+», «-» чи «@»: так записують формули Excel."
            : null;
    }

    public static string? Text(ImportRow row, string key) =>
        row.Cells.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

    public static string RequiredText(ImportRow row, string key, string title) =>
        Text(row, key) ?? throw new ImportException($"Не заповнено «{title}».", key);

    public static double? Number(ImportRow row, string key, string title)
    {
        var text = Text(row, key);
        if (text is null) return null;
        // Крапка чи кома як десятковий роздільник; пробіли між розрядами ігноруємо.
        var normalized = text.Replace(" ", "").Replace(" ", "").Replace(',', '.');
        if (!double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            || double.IsNaN(number) || double.IsInfinity(number))
            throw new ImportException($"«{title}»: «{text}» не є числом.", key);
        return number;
    }

    public static bool? Flag(ImportRow row, string key, string title)
    {
        var text = Text(row, key)?.ToLowerInvariant();
        if (text is null) return null;
        if (Yes.Contains(text)) return true;
        if (No.Contains(text)) return false;
        throw new ImportException($"«{title}»: допустимо «так» або «ні».", key);
    }
}
