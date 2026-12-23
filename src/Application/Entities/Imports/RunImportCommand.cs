using System.Text.RegularExpressions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Common.Settings;
using Domain.Models.Imports;
using FluentValidation;
using LanguageExt;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Entities.Imports;

/// <summary>Помилка самого запиту (а не рядків): невідомий тип, надто багато рядків, немає хеша.</summary>
public class ImportRequestException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

/// <summary>
/// Перевірка (<see cref="Commit"/> = false) і справжній імпорт йдуть одним шляхом: усі рядки
/// проводяться в транзакції, а перевірка й будь-яка помилка її відкочують. Тому підсумок
/// перевірки збігається з тим, що зробить імпорт.
/// </summary>
public record RunImportCommand : IRequest<Either<ImportRequestException, ImportResult>>
{
    public required string Type { get; init; }
    public required IReadOnlyList<ImportRow> Rows { get; init; }
    public ImportMode Mode { get; init; } = ImportMode.Skip;
    public bool Commit { get; init; }

    /// <summary>
    /// Імпортувати лише коректні рядки: помилкові пропускаються й повертаються в звіті.
    /// Типово (false) будь-яка помилка скасовує весь імпорт.
    /// </summary>
    public bool SkipInvalid { get; init; }

    /// <summary>SHA-256 файлу (hex): за ним повторний імпорт того самого файлу розпізнається.</summary>
    public string? FileHash { get; init; }
}

public class RunImportCommandHandler(
    IEnumerable<IImportType> types,
    IApplicationDbContext dbContext,
    IImportBatchRepository batches,
    ICurrentUser currentUser,
    ImportSettings settings,
    ILogger<RunImportCommandHandler> logger)
    : IRequestHandler<RunImportCommand, Either<ImportRequestException, ImportResult>>
{
    private static readonly Regex Phone = new(@"^\+[\d\s()-]{9,20}$", RegexOptions.Compiled);
    private static readonly Regex Sha256 = new("^[0-9a-f]{64}$", RegexOptions.Compiled);

    public async Task<Either<ImportRequestException, ImportResult>> Handle(
        RunImportCommand request, CancellationToken cancellationToken)
    {
        var type = types.FirstOrDefault(t => t.Key == request.Type);
        if (type is null) return new ImportRequestException(404, "Такого типу імпорту немає.");
        if (request.Rows.Count == 0) return new ImportRequestException(400, "У файлі немає рядків з даними.");
        if (request.Rows.Count > settings.MaxRows)
            return new ImportRequestException(400, $"У файлі більше {settings.MaxRows} рядків. Розділіть його на кілька.");

        var hash = request.FileHash?.ToLowerInvariant();
        if (request.Commit && (hash is null || !Sha256.IsMatch(hash)))
            return new ImportRequestException(400, "Потрібен хеш файлу (SHA-256).");
        if (currentUser.Id is not { } userId)
            return new ImportRequestException(401, "Потрібно увійти.");

        if (request.Commit && await batches.FindAsync(request.Type, hash!, cancellationToken) is { } previous)
            return new ImportResult(false, true, previous.Created, previous.Updated, previous.Skipped, [], []);

        var schema = await type.SchemaAsync(cancellationToken);
        var textKeys = schema.Columns.Where(c => c.Kind is ColumnKinds.Text or ColumnKinds.Choice)
            .Select(c => c.Key).ToHashSet();

        var errors = new List<ImportError>();
        var notes = new List<ImportNote>();
        int created = 0, updated = 0, skipped = 0;

        using var outer = await dbContext.BeginTransactionAsync(cancellationToken);
        foreach (var row in request.Rows.OrderBy(r => r.Number))
        {
            var unsafeCell = row.Cells
                .Where(c => textKeys.Contains(c.Key) && !string.IsNullOrWhiteSpace(c.Value))
                // «+380…» — телефон, а не формула.
                .Where(c => c.Key != "phone" || !Phone.IsMatch(c.Value!.Trim()))
                .Select(c => (c.Key, Problem: ImportCells.CheckText(c.Value!.Trim())))
                .FirstOrDefault(c => c.Problem is not null);
            if (unsafeCell.Problem is not null)
            {
                errors.Add(new ImportError(row.Number, unsafeCell.Key, unsafeCell.Problem));
                continue;
            }

            using var rowTransaction = await dbContext.BeginTransactionAsync(cancellationToken);
            RowOutcome outcome;
            try
            {
                outcome = await type.ApplyAsync(row, request.Mode, cancellationToken);
            }
            catch (ImportException ex)
            {
                outcome = RowOutcome.Fail(row.Number, ex.Message, ex.Column);
            }
            catch (ValidationException ex)
            {
                outcome = RowOutcome.Fail(row.Number, ex.Errors.FirstOrDefault()?.ErrorMessage ?? "Некоректні дані.");
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                outcome = RowOutcome.Fail(row.Number, "Такий запис уже існує.");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Рядок {Row} імпорту {Type} не оброблено.", row.Number, request.Type);
                outcome = RowOutcome.Fail(row.Number, "Не вдалося обробити рядок.");
            }

            if (outcome.Error is not null)
            {
                rowTransaction.Rollback();
                dbContext.ClearTracked();
                errors.Add(outcome.Error);
                continue;
            }

            rowTransaction.Commit();
            switch (outcome.Status)
            {
                case RowStatus.Created: created++; break;
                case RowStatus.Updated: updated++; break;
                default: skipped++; break;
            }

            if (outcome.Note is not null) notes.Add(outcome.Note);
        }

        // Режим «лише коректні рядки» зберігає придатні рядки навіть за наявності помилок,
        // але якщо придатних немає зовсім, зберігати нічого.
        var nothingToSave = created + updated + skipped == 0;
        if (!request.Commit || (errors.Count > 0 && (!request.SkipInvalid || nothingToSave)))
        {
            outer.Rollback();
            dbContext.ClearTracked();
            // Тимчасові паролі з відкоченого імпорту не існують: не показуємо їх.
            return new ImportResult(false, false, created, updated, skipped, errors, []);
        }

        try
        {
            await batches.AddAsync(
                ImportBatch.New(userId.Value, request.Type, hash!, request.Mode.ToString(), created, updated, skipped),
                cancellationToken);
        }
        catch (Exception ex) when (UniqueViolation.Is(ex))
        {
            // Той самий файл водночас надіслано двічі: переміг перший.
            outer.Rollback();
            dbContext.ClearTracked();
            var first = await batches.FindAsync(request.Type, hash!, cancellationToken);
            return new ImportResult(false, true, first?.Created ?? 0, first?.Updated ?? 0, first?.Skipped ?? 0, [], []);
        }
        outer.Commit();
        return new ImportResult(true, false, created, updated, skipped, errors, notes);
    }
}

/// <summary>Схеми всіх типів імпорту: колонки, підказки, допустимі значення з довідників компанії.</summary>
public record GetImportSchemasQuery : IRequest<IReadOnlyList<ImportSchema>>;

public class GetImportSchemasQueryHandler(IEnumerable<IImportType> types)
    : IRequestHandler<GetImportSchemasQuery, IReadOnlyList<ImportSchema>>
{
    public async Task<IReadOnlyList<ImportSchema>> Handle(
        GetImportSchemasQuery request, CancellationToken cancellationToken)
    {
        var schemas = new List<ImportSchema>();
        foreach (var type in types)
            schemas.Add(await type.SchemaAsync(cancellationToken));
        return schemas;
    }
}
