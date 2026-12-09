using Application.Common.Interfaces.Queries;
using Application.Entities.Brands.Commands;
using Application.Entities.Locations.Commands;
using Application.Entities.Models.Commands;
using Application.Entities.ToolTypes.Commands;
using Application.Entities.Tools.Commands;
using Application.Entities.Users.Commands;
using Domain.Models.Roles;
using Domain.Models.ToolInfo;
using Domain.Models.Users;
using LanguageExt;
using MediatR;

namespace Application.Entities.Imports;

/// <summary>
/// Один тип даних для імпорту. Рядки проводяться тими самими командами, що й звичайні дії в
/// панелі, тож перевірки й журнал синхронізації для телефонів працюють так само.
/// </summary>
public interface IImportType
{
    string Key { get; }

    Task<ImportSchema> SchemaAsync(CancellationToken cancellationToken);

    /// <summary>Виконує рядок; помилку даних кидає як <see cref="ImportException"/>.</summary>
    Task<RowOutcome> ApplyAsync(ImportRow row, ImportMode mode, CancellationToken cancellationToken);
}

internal static class ImportTypeExtensions
{
    public static T Unwrap<TLeft, T>(this Either<TLeft, T> result) where TLeft : Exception =>
        result.Match(value => value, error => throw new ImportException(error.Message));

    public static string Lower(this string value) => value.Trim().ToLowerInvariant();

    public static IReadOnlyList<string> Titles(this IEnumerable<string> titles) =>
        titles.Distinct().Order().ToList();
}

public static class ImportTypeKeys
{
    public const string ToolTypes = "tool-types";
    public const string Brands = "brands";
    public const string Models = "models";
    public const string Locations = "locations";
    public const string Workers = "workers";
    public const string Tools = "tools";
}

/// <summary>Довідник із однією колонкою «Назва» (типи інструментів, бренди).</summary>
internal abstract class TitleOnlyImport(string key, string title) : IImportType
{
    public string Key => key;

    public Task<ImportSchema> SchemaAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new ImportSchema(key, title, "title", false,
        [
            new ImportColumn("title", "Назва", true, ColumnKinds.Text, Example, Help)
        ]));

    protected abstract string Example { get; }
    protected abstract string Help { get; }
    protected abstract Task<bool> ExistsAsync(string title, CancellationToken cancellationToken);
    protected abstract Task CreateAsync(string title, CancellationToken cancellationToken);

    public async Task<RowOutcome> ApplyAsync(ImportRow row, ImportMode mode, CancellationToken cancellationToken)
    {
        var name = ImportCells.RequiredText(row, "title", "Назва");
        if (await ExistsAsync(name.Lower(), cancellationToken))
            return RowOutcome.Skipped();

        await CreateAsync(name, cancellationToken);
        return RowOutcome.Created();
    }
}

internal sealed class ToolTypesImport(ISender sender, IToolTypeQueries queries)
    : TitleOnlyImport(ImportTypeKeys.ToolTypes, "Типи інструментів")
{
    protected override string Example => "Шуруповерт";
    protected override string Help => "Назва типу інструмента. Однакові назви не дублюються.";

    protected override async Task<bool> ExistsAsync(string title, CancellationToken cancellationToken) =>
        (await queries.GetByTitleAsync(title, cancellationToken)).IsSome;

    protected override async Task CreateAsync(string title, CancellationToken cancellationToken) =>
        (await sender.Send(new CreateToolTypeCommand { Title = title }, cancellationToken)).Unwrap();
}

internal sealed class BrandsImport(ISender sender, IBrandQueries queries)
    : TitleOnlyImport(ImportTypeKeys.Brands, "Бренди")
{
    protected override string Example => "Bosch";
    protected override string Help => "Назва бренда. Однакові назви не дублюються.";

    protected override async Task<bool> ExistsAsync(string title, CancellationToken cancellationToken) =>
        (await queries.GetByTitleAsync(title, cancellationToken)).IsSome;

    protected override async Task CreateAsync(string title, CancellationToken cancellationToken) =>
        (await sender.Send(new CreateBrandCommand { Title = title }, cancellationToken)).Unwrap();
}

internal sealed class ModelsImport(
    ISender sender,
    IModelQueries models,
    IBrandQueries brands,
    IToolTypeQueries toolTypes) : IImportType
{
    public string Key => ImportTypeKeys.Models;

    public async Task<ImportSchema> SchemaAsync(CancellationToken cancellationToken) =>
        new(Key, "Моделі", "title", false,
        [
            new ImportColumn("title", "Назва моделі", true, ColumnKinds.Text, "GSR 120-LI",
                "Назва моделі в межах бренда й типу."),
            new ImportColumn("brand", "Бренд", true, ColumnKinds.Choice, "Bosch",
                "Бренд має вже бути в довіднику (вкладка «Бренди»).",
                (await brands.GetAllAsync(cancellationToken)).Select(b => b.Title).Titles()),
            new ImportColumn("toolType", "Тип інструмента", true, ColumnKinds.Choice, "Шуруповерт",
                "Тип має вже бути в довіднику (вкладка «Типи інструментів»).",
                (await toolTypes.GetAllAsync(cancellationToken)).Select(t => t.Title).Titles())
        ]);

    public async Task<RowOutcome> ApplyAsync(ImportRow row, ImportMode mode, CancellationToken cancellationToken)
    {
        var title = ImportCells.RequiredText(row, "title", "Назва моделі");
        var brandTitle = ImportCells.RequiredText(row, "brand", "Бренд");
        var typeTitle = ImportCells.RequiredText(row, "toolType", "Тип інструмента");

        var brand = (await brands.GetByTitleAsync(brandTitle.Lower(), cancellationToken))
            .MatchUnsafe(b => b, () => null)
            ?? throw new ImportException($"Бренда «{brandTitle}» немає в довіднику.", "brand");
        var type = (await toolTypes.GetByTitleAsync(typeTitle.Lower(), cancellationToken))
            .MatchUnsafe(t => t, () => null)
            ?? throw new ImportException($"Типу «{typeTitle}» немає в довіднику.", "toolType");

        if ((await models.GetByBrandTypeTitleAsync(brand.Id, type.Id, title.Lower(), cancellationToken)).IsSome)
            return RowOutcome.Skipped();

        (await sender.Send(new CreateModelCommand
        {
            Title = title,
            BrandId = brand.Id.Value,
            ToolTypeId = type.Id.Value
        }, cancellationToken)).Unwrap();
        return RowOutcome.Created();
    }
}

internal sealed class LocationsImport(
    ISender sender,
    ILocationsQueries locations,
    ILocationTypeQueries locationTypes) : IImportType
{
    public string Key => ImportTypeKeys.Locations;

    public async Task<ImportSchema> SchemaAsync(CancellationToken cancellationToken) =>
        new(Key, "Локації (об'єкти й склади)", "name", true,
        [
            new ImportColumn("name", "Назва", true, ColumnKinds.Text, "Склад на Оболоні", "Унікальна назва локації."),
            new ImportColumn("type", "Тип", true, ColumnKinds.Choice, "склад", "Тип локації з довідника.",
                (await locationTypes.GetAllAsync(cancellationToken)).Select(t => t.Title).Titles()),
            new ImportColumn("address", "Адреса", false, ColumnKinds.Text, "Київ, вул. Богатирська, 1", "Необов'язково."),
            new ImportColumn("latitude", "Широта", true, ColumnKinds.Number, "50.5012",
                "Градуси від -90 до 90, крапка або кома як роздільник."),
            new ImportColumn("longitude", "Довгота", true, ColumnKinds.Number, "30.4651",
                "Градуси від -180 до 180."),
            new ImportColumn("active", "Активна", false, ColumnKinds.Bool, "так", "«так» (типово) або «ні».")
        ]);

    public async Task<RowOutcome> ApplyAsync(ImportRow row, ImportMode mode, CancellationToken cancellationToken)
    {
        var name = ImportCells.RequiredText(row, "name", "Назва");
        var typeTitle = ImportCells.RequiredText(row, "type", "Тип");
        var latitude = ImportCells.Number(row, "latitude", "Широта")
                       ?? throw new ImportException("Не заповнено «Широта».", "latitude");
        var longitude = ImportCells.Number(row, "longitude", "Довгота")
                        ?? throw new ImportException("Не заповнено «Довгота».", "longitude");
        if (latitude is < -90 or > 90) throw new ImportException("«Широта» має бути від -90 до 90.", "latitude");
        if (longitude is < -180 or > 180) throw new ImportException("«Довгота» має бути від -180 до 180.", "longitude");
        var active = ImportCells.Flag(row, "active", "Активна");

        var type = (await locationTypes.GetByTitleAsync(typeTitle.Lower(), cancellationToken))
            .MatchUnsafe(t => t, () => null)
            ?? throw new ImportException($"Типу локації «{typeTitle}» немає в довіднику.", "type");
        var address = ImportCells.Text(row, "address");

        var existing = (await locations.GetByTitleAsync(name, cancellationToken)).MatchUnsafe(l => l, () => null);
        if (existing is null)
        {
            (await sender.Send(new CreateLocationCommand
            {
                Name = name,
                LocationTypeId = type.Id.Value,
                Address = address,
                Latitude = latitude,
                Longitude = longitude,
                IsActive = active ?? true
            }, cancellationToken)).Unwrap();
            return RowOutcome.Created();
        }

        if (mode == ImportMode.Skip) return RowOutcome.Skipped();

        (await sender.Send(new UpdateLocationCommand
        {
            LocationId = existing.Id.Value,
            Name = name,
            LocationTypeId = type.Id.Value,
            Address = address,
            Latitude = latitude,
            Longitude = longitude,
            IsActive = active
        }, cancellationToken)).Unwrap();
        return RowOutcome.Updated();
    }
}

internal sealed class WorkersImport(
    ISender sender,
    IUsersQueries users,
    IRolesQueries roles) : IImportType
{
    public string Key => ImportTypeKeys.Workers;

    public Task<ImportSchema> SchemaAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new ImportSchema(Key, "Працівники", "username", true,
        [
            new ImportColumn("fullName", "ПІБ", true, ColumnKinds.Text, "Іваненко Петро Олексійович", "Повне ім'я."),
            new ImportColumn("username", "Логін", true, ColumnKinds.Text, "ivanenko.p",
                "Унікальний у всій системі: латиниця, цифри, крапка, дефіс, підкреслення; від 3 до 32 символів."),
            new ImportColumn("role", "Роль", true, ColumnKinds.Choice, RoleNames.Worker,
                "«worker» — працівник, «admin» — адміністратор (адміністратора призначає лише замовник).",
                [RoleNames.Admin, RoleNames.Worker]),
            new ImportColumn("phone", "Телефон", false, ColumnKinds.Text, "+380501234567", "У форматі +380… або 0…"),
            new ImportColumn("email", "Пошта", false, ColumnKinds.Text, "ivanenko@example.com", "Необов'язково."),
            new ImportColumn("active", "Активний", false, ColumnKinds.Bool, "так", "«так» (типово) або «ні».")
        ]));

    public async Task<RowOutcome> ApplyAsync(ImportRow row, ImportMode mode, CancellationToken cancellationToken)
    {
        var fullName = ImportCells.RequiredText(row, "fullName", "ПІБ");
        var username = ImportCells.RequiredText(row, "username", "Логін");
        var roleTitle = ImportCells.RequiredText(row, "role", "Роль");
        var phone = ImportCells.Text(row, "phone");
        var email = ImportCells.Text(row, "email");
        var active = ImportCells.Flag(row, "active", "Активний");

        var role = (await roles.GetByTitleAsync(roleTitle.Lower(), cancellationToken)).MatchUnsafe(r => r, () => null);
        if (role is null || role.Title is not (RoleNames.Admin or RoleNames.Worker))
            throw new ImportException("«Роль»: допустимо «worker» або «admin».", "role");

        var existing = (await users.GetByLoginAsync(Domain.Models.Users.Logins.NormalizeUsername(username), cancellationToken))
            .MatchUnsafe(u => u, () => null);
        if (existing is null)
        {
            var created = (await sender.Send(new CreateUserCommand
            {
                FullName = fullName,
                Username = username,
                Email = email,
                Phone = phone,
                RoleId = role.Id.Value,
                IsActive = active ?? true
            }, cancellationToken)).Unwrap();
            // Пароль показується один раз у відповіді; у базі лише його геш.
            return RowOutcome.Created(new ImportNote(row.Number, username, created.TemporaryPassword));
        }

        if (mode == ImportMode.Skip) return RowOutcome.Skipped();

        (await sender.Send(new UpdateUserCommand
        {
            UserId = existing.Id.Value,
            FullName = fullName,
            Email = email ?? "",
            Phone = phone ?? "",
            RoleId = role.Id.Value
        }, cancellationToken)).Unwrap();
        return RowOutcome.Updated();
    }
}

internal sealed class ToolsImport(
    ISender sender,
    IToolsQueries tools,
    IToolTypeQueries toolTypes,
    IBrandQueries brands,
    IModelQueries models,
    IToolStatusQueries statuses) : IImportType
{
    public string Key => ImportTypeKeys.Tools;

    public async Task<ImportSchema> SchemaAsync(CancellationToken cancellationToken) =>
        new(Key, "Інструменти", "serialNumber", true,
        [
            new ImportColumn("toolType", "Тип", true, ColumnKinds.Choice, "Шуруповерт", "Тип з довідника.",
                (await toolTypes.GetAllAsync(cancellationToken)).Select(t => t.Title).Titles()),
            new ImportColumn("brand", "Бренд", false, ColumnKinds.Choice, "Bosch", "Бренд з довідника.",
                (await brands.GetAllAsync(cancellationToken)).Select(b => b.Title).Titles()),
            new ImportColumn("model", "Модель", false, ColumnKinds.Text, "GSR 120-LI",
                "Потрібен і бренд; модель має бути в довіднику (вкладка «Моделі»)."),
            new ImportColumn("status", "Статус", true, ColumnKinds.Choice, "доступний", "Статус з довідника.",
                (await statuses.GetAllAsync(cancellationToken)).Select(s => s.Title).Titles()),
            new ImportColumn("serialNumber", "Серійний номер", false, ColumnKinds.Text, "SN-000123",
                "За ним знаходимо наявний інструмент. Без номера інструмент завжди створюється новий."),
            new ImportColumn("price", "Ціна придбання, ₴", false, ColumnKinds.Number, "3200",
                "Потрібна для оцінки збитку; типово 0.")
        ]);

    public async Task<RowOutcome> ApplyAsync(ImportRow row, ImportMode mode, CancellationToken cancellationToken)
    {
        var typeTitle = ImportCells.RequiredText(row, "toolType", "Тип");
        var statusTitle = ImportCells.RequiredText(row, "status", "Статус");
        var brandTitle = ImportCells.Text(row, "brand");
        var modelTitle = ImportCells.Text(row, "model");
        var serial = ImportCells.Text(row, "serialNumber");
        var price = ImportCells.Number(row, "price", "Ціна придбання");
        if (price is < 0) throw new ImportException("«Ціна придбання» не може бути від'ємною.", "price");
        if (modelTitle is not null && brandTitle is null)
            throw new ImportException("Для моделі потрібно вказати й бренд.", "brand");

        var type = (await toolTypes.GetByTitleAsync(typeTitle.Lower(), cancellationToken)).MatchUnsafe(t => t, () => null)
                   ?? throw new ImportException($"Типу «{typeTitle}» немає в довіднику.", "toolType");
        var status = (await statuses.GetByTitleAsync(statusTitle.Lower(), cancellationToken)).MatchUnsafe(s => s, () => null)
                     ?? throw new ImportException($"Статусу «{statusTitle}» немає в довіднику.", "status");

        Brand? brand = null;
        if (brandTitle is not null)
            brand = (await brands.GetByTitleAsync(brandTitle.Lower(), cancellationToken)).MatchUnsafe(b => b, () => null)
                    ?? throw new ImportException($"Бренда «{brandTitle}» немає в довіднику.", "brand");

        Model? model = null;
        if (modelTitle is not null && brand is not null)
            model = (await models.GetByBrandTypeTitleAsync(brand.Id, type.Id, modelTitle.Lower(), cancellationToken))
                    .MatchUnsafe(m => m, () => null)
                    ?? throw new ImportException(
                        $"Моделі «{modelTitle}» (бренд «{brandTitle}», тип «{typeTitle}») немає в довіднику.", "model");

        var existing = serial is null
            ? null
            : (await tools.GetBySerialAsync(serial, cancellationToken)).MatchUnsafe(t => t, () => null);

        if (existing is null)
        {
            (await sender.Send(new CreateToolCommand
            {
                ToolTypeId = type.Id.Value,
                BrandId = brand?.Id.Value,
                ModelId = model?.Id.Value,
                ToolStatusId = status.Id.Value,
                SerialNumber = serial,
                Price = (decimal)(price ?? 0)
            }, cancellationToken)).Unwrap();
            return RowOutcome.Created();
        }

        if (mode == ImportMode.Skip) return RowOutcome.Skipped();

        (await sender.Send(new UpdateToolCommand
        {
            ToolId = existing.Id.Value,
            ToolTypeId = type.Id.Value,
            BrandId = brand?.Id.Value,
            ModelId = model?.Id.Value,
            SerialNumber = serial,
            Price = price is null ? null : (decimal)price.Value,
            ToolStatusId = status.Id.Value
        }, cancellationToken)).Unwrap();
        return RowOutcome.Updated();
    }
}
