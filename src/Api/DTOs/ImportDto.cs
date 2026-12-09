using Application.Entities.Imports;

namespace Api.DTOs
{
    public record ImportRowDto(int Row, Dictionary<string, string?>? Cells);

    /// <param name="Mode"><c>skip</c> (типово) або <c>update</c>.</param>
    /// <param name="FileHash">SHA-256 файлу (hex): потрібен для справжнього імпорту.</param>
    /// <param name="SkipInvalid">
    /// <c>true</c> — імпортувати лише коректні рядки, а помилкові пропустити й повернути в звіті.
    /// Типово (<c>false</c>) будь-яка помилка скасовує весь імпорт.
    /// </param>
    public record ImportRequestDto(
        string? Mode, string? FileHash, IReadOnlyList<ImportRowDto>? Rows, bool SkipInvalid = false);

    public record ImportColumnDto(
        string Key, string Title, bool Required, string Kind, string Example, string Help, IReadOnlyList<string>? Choices,
        bool AllowNew)
    {
        public static ImportColumnDto From(ImportColumn c) =>
            new(c.Key, c.Title, c.Required, c.Kind, c.Example, c.Help, c.Choices, c.AllowNew);
    }

    public record ImportSchemaDto(
        string Type, string Title, string KeyColumn, bool CanUpdate, IReadOnlyList<ImportColumnDto> Columns)
    {
        public static ImportSchemaDto From(ImportSchema s) =>
            new(s.Type, s.Title, s.KeyColumn, s.CanUpdate, s.Columns.Select(ImportColumnDto.From).ToList());
    }

    public record ImportSchemasDto(int MaxRows, int MaxFileMegabytes, IReadOnlyList<ImportSchemaDto> Types);

    public record ImportErrorDto(int Row, string? Column, string Message);

    public record ImportNoteDto(int Row, string Key, string Secret);

    public record ImportResultDto(
        bool Applied,
        bool AlreadyImported,
        int Created,
        int Updated,
        int Skipped,
        IReadOnlyList<ImportErrorDto> Errors,
        IReadOnlyList<ImportNoteDto> Notes)
    {
        public static ImportResultDto From(ImportResult r) => new(
            r.Applied, r.AlreadyImported, r.Created, r.Updated, r.Skipped,
            r.Errors.Select(e => new ImportErrorDto(e.Row, e.Column, e.Message)).ToList(),
            r.Notes.Select(n => new ImportNoteDto(n.Row, n.Key, n.Secret)).ToList());
    }
}
