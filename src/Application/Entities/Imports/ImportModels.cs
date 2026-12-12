using Application.Common.Localization;

namespace Application.Entities.Imports;

public enum ImportMode
{
    /// <summary>Наявні записи (за ключем) пропускаються.</summary>
    Skip,

    /// <summary>Наявні записи оновлюються значеннями з файлу.</summary>
    Update
}

public static class ColumnKinds
{
    public const string Text = "text";
    public const string Number = "number";
    public const string Choice = "choice";
    public const string Bool = "bool";
}

/// <param name="AllowNew">Для списку: можна вписати й нове значення, воно створиться в довіднику.</param>
/// <param name="Choices">Для <see cref="ColumnKinds.Choice"/>: допустимі значення (з довідників компанії).</param>
public record ImportColumn(
    string Key,
    string Title,
    bool Required,
    string Kind,
    string Example,
    string Help,
    IReadOnlyList<string>? Choices = null,
    bool AllowNew = false);

/// <param name="KeyColumn">За яким полем шукаємо наявний запис.</param>
public record ImportSchema(
    string Type,
    string Title,
    string KeyColumn,
    bool CanUpdate,
    IReadOnlyList<ImportColumn> Columns);

public record ImportRow(int Number, IReadOnlyDictionary<string, string?> Cells);

public record ImportError(int Row, string? Column, string Message)
{
    /// <summary>Код і параметри тексту: панель показує помилку мовою користувача.</summary>
    public string? Code => ErrorCodes.OfMessage(Message)?.Code;

    public IReadOnlyDictionary<string, string>? Params => ErrorCodes.OfMessage(Message)?.Params;
}

/// <summary>Тимчасовий пароль нового працівника: показується один раз у відповіді на імпорт.</summary>
public record ImportNote(int Row, string Key, string Secret);

public record ImportResult(
    bool Applied,
    bool AlreadyImported,
    int Created,
    int Updated,
    int Skipped,
    IReadOnlyList<ImportError> Errors,
    IReadOnlyList<ImportNote> Notes);

public enum RowStatus { Created, Updated, Skipped }

/// <summary>Результат одного рядка: або статус, або помилка (рядок тоді не зберігається).</summary>
public record RowOutcome(RowStatus? Status, ImportError? Error = null, ImportNote? Note = null)
{
    public static RowOutcome Created(ImportNote? note = null) => new(RowStatus.Created, Note: note);
    public static RowOutcome Updated() => new(RowStatus.Updated);
    public static RowOutcome Skipped() => new(RowStatus.Skipped);
    public static RowOutcome Fail(int row, string message, string? column = null) =>
        new(null, new ImportError(row, column, message));
}

public class ImportException(string message, string? column = null) : Exception(message)
{
    public string? Column { get; } = column;
}
