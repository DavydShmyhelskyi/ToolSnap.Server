using Application.Common.Interfaces;
using Application.Common.Security;
using Application.Common.Interfaces.Queries;
using Application.Entities.Brands.Commands;
using Application.Entities.Locations.Commands;
using Application.Entities.Models.Commands;
using Application.Entities.ToolTypes.Commands;
using Application.Entities.Tools.Commands;
using Application.Entities.Users.Commands;
using Application.Entities.VehicleBrands.Commands;
using Application.Entities.VehicleCategories.Commands;
using Application.Entities.VehicleModels.Commands;
using Application.Entities.Vehicles.Commands;
using Domain.Models.Vehicles;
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
    public const string Locations = "locations";
    public const string Workers = "workers";
    public const string Tools = "tools";
    public const string Vehicles = "vehicles";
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
            new ImportColumn("type", "Тип", false, ColumnKinds.Choice, "склад",
                "Тип локації зі списку. Якщо не вказано, буде «склад».",
                (await locationTypes.GetAllAsync(cancellationToken)).Select(t => t.Title).Titles()),
            new ImportColumn("address", "Адреса", false, ColumnKinds.Text, "Київ, вул. Богатирська, 1",
                "Необов'язково, якщо вказано координати. Без координат панель сама визначить їх за адресою."),
            new ImportColumn("latitude", "Широта", false, ColumnKinds.Number, "50.5012",
                "Необов'язково, якщо є адреса. Градуси від -90 до 90, крапка або кома як роздільник."),
            new ImportColumn("longitude", "Довгота", false, ColumnKinds.Number, "30.4651",
                "Необов'язково, якщо є адреса. Градуси від -180 до 180."),
            new ImportColumn("active", "Активна", false, ColumnKinds.Bool, "так", "«так» (типово) або «ні».")
        ]);

    // Панель сама підставляє координати за адресою; якщо їх усе ж немає, адреса не знайдена.
    private static string NoCoordinates(string? address) => address is null
        ? "Вкажіть широту й довготу або адресу, за якою їх можна визначити."
        : "Координати не визначено: вкажіть широту й довготу або уточніть адресу.";

    public async Task<RowOutcome> ApplyAsync(ImportRow row, ImportMode mode, CancellationToken cancellationToken)
    {
        var name = ImportCells.RequiredText(row, "name", "Назва");
        var typeTitle = ImportCells.Text(row, "type") ?? "склад";
        var address = ImportCells.Text(row, "address");
        var latitude = ImportCells.Number(row, "latitude", "Широта")
                       ?? throw new ImportException(NoCoordinates(address), "latitude");
        var longitude = ImportCells.Number(row, "longitude", "Довгота")
                        ?? throw new ImportException(NoCoordinates(address), "longitude");
        if (latitude is < -90 or > 90) throw new ImportException("«Широта» має бути від -90 до 90.", "latitude");
        if (longitude is < -180 or > 180) throw new ImportException("«Довгота» має бути від -180 до 180.", "longitude");
        var active = ImportCells.Flag(row, "active", "Активна");

        var type = (await locationTypes.GetByTitleAsync(typeTitle.Lower(), cancellationToken))
            .MatchUnsafe(t => t, () => null)
            ?? throw new ImportException($"Типу локації «{typeTitle}» немає в довіднику.", "type");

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
    IRolesQueries roles,
    ICurrentUser currentUser,
    LoginAttempts attempts) : IImportType
{
    public string Key => ImportTypeKeys.Workers;

    private const string WorkerRole = "працівник";
    private const string AdminRole = "адміністратор";

    public Task<ImportSchema> SchemaAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new ImportSchema(Key, "Працівники", "username", true,
        [
            new ImportColumn("fullName", "ПІБ", true, ColumnKinds.Text, "Іваненко Петро Олексійович", "Повне ім'я."),
            new ImportColumn("username", "Логін", true, ColumnKinds.Text, "ivanenko.p",
                "Унікальний у всій системі: латиниця, цифри, крапка, дефіс, підкреслення; від 3 до 32 символів."),
            new ImportColumn("role", "Роль", false, ColumnKinds.Choice, WorkerRole,
                "«працівник» (якщо не вказано) або «адміністратор» (його призначає лише власник компанії).",
                [WorkerRole, AdminRole]),
            new ImportColumn("phone", "Телефон", false, ColumnKinds.Text, "+380501234567", "У форматі +380… або 0…"),
            new ImportColumn("email", "Пошта", false, ColumnKinds.Text, "ivanenko@example.com", "Необов'язково."),
            new ImportColumn("active", "Активний", false, ColumnKinds.Bool, "так", "«так» (типово) або «ні».")
        ]));

    public async Task<RowOutcome> ApplyAsync(ImportRow row, ImportMode mode, CancellationToken cancellationToken)
    {
        var fullName = ImportCells.RequiredText(row, "fullName", "ПІБ");
        var username = ImportCells.RequiredText(row, "username", "Логін");
        // Українські назви ролей; англійські й літери «п»/«а» теж розуміємо.
        var roleTitle = (ImportCells.Text(row, "role") ?? WorkerRole).Lower() switch
        {
            "працівник" or "п" or "worker" or "w" => RoleNames.Worker,
            "адміністратор" or "адмін" or "а" or "admin" or "a" => RoleNames.Admin,
            var other => throw new ImportException($"«Роль»: допустимо «{WorkerRole}» або «{AdminRole}», а не «{other}».", "role")
        };
        var phone = ImportCells.Text(row, "phone");
        var email = ImportCells.Text(row, "email");
        var active = ImportCells.Flag(row, "active", "Активний");

        var role = (await roles.GetByTitleAsync(roleTitle.Lower(), cancellationToken)).MatchUnsafe(r => r, () => null);
        if (role is null || role.Title is not (RoleNames.Admin or RoleNames.Worker))
            throw new ImportException("«Роль» не знайдено.", "role");

        // Пошук нижче знаходить людину й за телефоном чи поштою в будь-якій компанії, тож пускаємо до нього лише справжні логіни.
        if (!Domain.Models.Users.Logins.IsValidUsername(username))
            throw new ImportException("Ім'я користувача: 3–32 латинські літери, цифри, крапка, дефіс чи підкреслення; перша — літера.",
                "username");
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

        // Логіни унікальні в усій системі: цей може належати людині з іншої компанії. Після межі відповідь така сама, як про
        // вільний логін, разом зі стовпцем: інакше зайнятість видно й далі.
        if ((await users.GetByIdAsync(existing.Id, cancellationToken)).IsNone)
            throw attempts.TryAskIfTaken(currentUser.Id?.Value ?? Guid.Empty)
                ? new ImportException("Таке ім'я користувача вже зайняте.", "username")
                : new ImportException("Забагато спроб. Спробуйте трохи пізніше.");

        if (mode == ImportMode.Skip) return RowOutcome.Skipped();

        (await sender.Send(new UpdateUserCommand
        {
            UserId = existing.Id.Value,
            FullName = fullName,
            // Порожня клітинка чи відсутня колонка нічого не стирає.
            Email = email,
            Phone = phone,
            RoleId = ImportCells.Text(row, "role") is null ? null : role.Id.Value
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
            new ImportColumn("toolType", "Тип", true, ColumnKinds.Choice, "Шуруповерт",
                "Оберіть зі списку або впишіть свій: нового типу в довіднику ще немає, він з'явиться сам.",
                (await toolTypes.GetAllAsync(cancellationToken)).Select(t => t.Title).Titles(), AllowNew: true),
            new ImportColumn("brand", "Бренд", false, ColumnKinds.Choice, "Bosch",
                "Оберіть зі списку або впишіть свій: нового бренда в довіднику ще немає, він з'явиться сам.",
                (await brands.GetAllAsync(cancellationToken)).Select(b => b.Title).Titles(), AllowNew: true),
            new ImportColumn("model", "Модель", false, ColumnKinds.Text, "GSR 120-LI",
                "Потрібен і бренд. Нова модель додасться в довідник сама."),
            new ImportColumn("status", "Статус", true, ColumnKinds.Choice, "доступний",
                "«Доступний» або позначка: на обслуговуванні, втрачений, списаний. «Видано» рахується з видач.",
                (await statuses.GetAllAsync(cancellationToken)).Select(s => s.Title)
                .Where(title => title != Domain.Models.SystemEntries.ToolInUse).Titles()),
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

        // Типи, бренди й моделі, яких ще немає в довіднику, створюються разом з інструментом.
        var type = (await toolTypes.GetByTitleAsync(typeTitle.Lower(), cancellationToken)).MatchUnsafe(t => t, () => null)
                   ?? (await sender.Send(new CreateToolTypeCommand { Title = typeTitle }, cancellationToken)).Unwrap();
        var status = (await statuses.GetByTitleAsync(statusTitle.Lower(), cancellationToken)).MatchUnsafe(s => s, () => null)
                     ?? throw new ImportException($"Статусу «{statusTitle}» немає в довіднику.", "status");

        Brand? brand = null;
        if (brandTitle is not null)
            brand = (await brands.GetByTitleAsync(brandTitle.Lower(), cancellationToken)).MatchUnsafe(b => b, () => null)
                    ?? (await sender.Send(new CreateBrandCommand { Title = brandTitle }, cancellationToken)).Unwrap();

        Model? model = null;
        if (modelTitle is not null && brand is not null)
            model = (await models.GetByBrandTypeTitleAsync(brand.Id, type.Id, modelTitle.Lower(), cancellationToken))
                    .MatchUnsafe(m => m, () => null)
                    ?? (await sender.Send(new CreateModelCommand
                    {
                        Title = modelTitle,
                        BrandId = brand.Id.Value,
                        ToolTypeId = type.Id.Value
                    }, cancellationToken)).Unwrap();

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

/// <summary>
/// Техніка й машини (вантажівки, автокрани, екскаватори, причепи): окремі фізичні одиниці.
/// Категорія, бренд і модель, яких ще немає, створюються разом із технікою.
/// </summary>
internal sealed class VehiclesImport(
    ISender sender,
    IVehicleQueries vehicles,
    IVehicleCategoryQueries categories,
    IVehicleBrandQueries brands,
    IVehicleModelQueries models,
    IVehicleStatusQueries statuses) : IImportType
{
    public string Key => ImportTypeKeys.Vehicles;

    private const string Kilometers = "км";
    private const string EngineHours = "мотогодини";
    private const string NoUnit = "не міряється";

    public async Task<ImportSchema> SchemaAsync(CancellationToken cancellationToken) =>
        new(Key, "Техніка й машини", "plateNumber", true,
        [
            new ImportColumn("category", "Вид", true, ColumnKinds.Choice, "самоскид",
                "Вид техніки зі списку або свій: нового виду в довіднику ще немає, він з'явиться сам.",
                (await categories.GetAllAsync(cancellationToken)).Select(c => c.Title).Titles(), AllowNew: true),
            new ImportColumn("brand", "Марка", false, ColumnKinds.Choice, "MAN",
                "Марка зі списку або своя: нова з'явиться в довіднику сама.",
                (await brands.GetAllAsync(cancellationToken)).Select(b => b.Title).Titles(), AllowNew: true),
            new ImportColumn("model", "Модель", false, ColumnKinds.Text, "TGS 33.400",
                "Потрібна й марка. Нова модель додасться в довідник сама."),
            new ImportColumn("status", "Статус", true, ColumnKinds.Choice, "в роботі", "Статус зі списку.",
                (await statuses.GetAllAsync(cancellationToken)).Select(s => s.Title).Titles()),
            new ImportColumn("plateNumber", "Держномер", false, ColumnKinds.Text, "AA1234BB",
                "За ним знаходимо наявну одиницю. Без номера потрібен VIN."),
            new ImportColumn("vin", "VIN", false, ColumnKinds.Text, "WMAN0000000000001", "Якщо немає держномера."),
            new ImportColumn("year", "Рік випуску", false, ColumnKinds.Number, "2019", "Чотири цифри."),
            new ImportColumn("price", "Вартість, ₴", false, ColumnKinds.Number, "2500000", "Лише число; типово 0."),
            new ImportColumn("unit", "Облік напрацювання", false, ColumnKinds.Choice, Kilometers,
                "Лише для нового виду: «км» (типово), «мотогодини» або «не міряється».",
                [Kilometers, EngineHours, NoUnit])
        ]);

    public async Task<RowOutcome> ApplyAsync(ImportRow row, ImportMode mode, CancellationToken cancellationToken)
    {
        var categoryTitle = ImportCells.RequiredText(row, "category", "Вид");
        var statusTitle = ImportCells.RequiredText(row, "status", "Статус");
        var brandTitle = ImportCells.Text(row, "brand");
        var modelTitle = ImportCells.Text(row, "model");
        var plate = ImportCells.Text(row, "plateNumber");
        var vin = ImportCells.Text(row, "vin");
        var year = ImportCells.Number(row, "year", "Рік випуску");
        var price = ImportCells.Number(row, "price", "Вартість");
        if (plate is null && vin is null)
            throw new ImportException("Вкажіть держномер або VIN.", "plateNumber");
        if (modelTitle is not null && brandTitle is null)
            throw new ImportException("Для моделі потрібно вказати й марку.", "brand");
        if (year is not null && (year != Math.Floor(year.Value) || year is < 1900 or > 2100))
            throw new ImportException("«Рік випуску» має бути роком, наприклад 2019.", "year");
        if (price is < 0) throw new ImportException("«Вартість» не може бути від'ємною.", "price");

        var unit = (ImportCells.Text(row, "unit") ?? Kilometers).Lower() switch
        {
            Kilometers => VehicleUsageUnit.Kilometers,
            EngineHours => VehicleUsageUnit.EngineHours,
            "не міряється" => VehicleUsageUnit.None,
            var other => throw new ImportException($"«Облік напрацювання»: «{other}» не підходить.", "unit")
        };

        var status = (await statuses.GetByTitleAsync(statusTitle.Lower(), cancellationToken)).MatchUnsafe(s => s, () => null)
                     ?? throw new ImportException($"Статусу «{statusTitle}» немає в довіднику.", "status");
        var category = (await categories.GetByTitleAsync(categoryTitle.Lower(), cancellationToken)).MatchUnsafe(c => c, () => null)
                       ?? (await sender.Send(
                           new CreateVehicleCategoryCommand { Title = categoryTitle, UsageUnit = unit },
                           cancellationToken)).Unwrap();

        VehicleBrand? brand = null;
        if (brandTitle is not null)
            brand = (await brands.GetByTitleAsync(brandTitle.Lower(), cancellationToken)).MatchUnsafe(b => b, () => null)
                    ?? (await sender.Send(new CreateVehicleBrandCommand { Title = brandTitle }, cancellationToken)).Unwrap();

        VehicleModel? model = null;
        if (modelTitle is not null && brand is not null)
            model = (await models.GetByKeyAsync(brand.Id, category.Id, modelTitle.Lower(), cancellationToken))
                    .MatchUnsafe(m => m, () => null)
                    ?? (await sender.Send(new CreateVehicleModelCommand
                    {
                        Title = modelTitle,
                        VehicleBrandId = brand.Id.Value,
                        VehicleCategoryId = category.Id.Value
                    }, cancellationToken)).Unwrap();

        var existing = (await vehicles.GetByPlateOrVinAsync(plate ?? vin!, cancellationToken)).MatchUnsafe(v => v, () => null);
        if (existing is null)
        {
            (await sender.Send(new CreateVehicleCommand
            {
                VehicleCategoryId = category.Id.Value,
                VehicleBrandId = brand?.Id.Value,
                VehicleModelId = model?.Id.Value,
                VehicleStatusId = status.Id.Value,
                PlateNumber = plate,
                Vin = vin,
                YearMade = year is null ? null : (int)year.Value,
                Price = (decimal)(price ?? 0)
            }, cancellationToken)).Unwrap();
            return RowOutcome.Created();
        }

        if (mode == ImportMode.Skip) return RowOutcome.Skipped();

        (await sender.Send(new UpdateVehicleCommand
        {
            Id = existing.Id.Value,
            VehicleCategoryId = category.Id.Value,
            VehicleBrandId = brand?.Id.Value,
            VehicleModelId = model?.Id.Value,
            PlateNumber = plate,
            Vin = vin,
            YearMade = year is null ? null : (int)year.Value,
            Price = price is null ? null : (decimal)price.Value
        }, cancellationToken)).Unwrap();
        return RowOutcome.Updated();
    }
}
