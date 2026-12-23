using Domain.Models;
using Domain.Models.Companies;
using Domain.Models.Locations;
using Domain.Models.PhotoSessions;
using Domain.Models.Roles;
using Domain.Models.ToolInfo;
using Domain.Models.ToolPhotos;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Persistence;

public class ApplicationDbContextInitialiser(
    ILogger<ApplicationDbContextInitialiser> logger,
    ApplicationDbContext dbContext,
    IConfiguration configuration)
{
    private const string SystemCompanyName = "ToolSnap System";

    // Назви, за якими клієнти шукають довідники ПО ТЕКСТУ, тому їх не можна
    // перекладати: мобільний бере action-types/by-title/{take|return} і
    // tool-photos/file?photoTypeTitle=front.


    private static readonly string[] LocationTypes = ["склад", "об'єкт"];

    // Тип інструмента відповідає на питання «що це»: дриль, молоток, болгарка.
    private static readonly string[] ToolTypes =
    [
        "дриль", "шуруповерт", "перфоратор", "болгарка", "пила",
        "молоток", "викрутка", "бетономішалка", "тример"
    ];

    // Підтип — «чим працює»: джерело живлення чи спосіб приводу. Належить
    // моделі, бо та сама пила буває і електричною, і бензиновою.
    private static readonly string[] ToolSubtypes =
        ["електричний", "бензиновий", "ручний"];

    private static readonly string[] Brands = ["generic", "bosch", "makita", "dewalt"];

    // ---- Модуль техніки -----------------------------------------------------
    // Бренди техніки ведуться окремо від брендів інструменту.
    private static readonly string[] VehicleBrands =
        ["generic", "mercedes-benz", "man", "volvo", "scania", "ford", "jcb", "caterpillar", "komatsu"];


    private static readonly string[] VehicleDocumentTypes =
        ["осцпв", "каско", "техпаспорт", "дозвіл", "тахограф"];

    // Категорія визначає, чим міряється напрацювання: дорожня техніка -
    // кілометрами, спецтехніка - мотогодинами, причепи не міряються.
    private static readonly (string Title, VehicleUsageUnit Unit)[] VehicleCategories =
    [
        ("бус", VehicleUsageUnit.Kilometers),
        ("мікроавтобус", VehicleUsageUnit.Kilometers),
        ("вантажівка", VehicleUsageUnit.Kilometers),
        ("сідловий тягач", VehicleUsageUnit.Kilometers),
        ("самоскид", VehicleUsageUnit.Kilometers),
        ("фургон", VehicleUsageUnit.Kilometers),
        ("легковий", VehicleUsageUnit.Kilometers),
        ("причіп", VehicleUsageUnit.None),
        ("напівпричіп", VehicleUsageUnit.None),
        ("автокран", VehicleUsageUnit.EngineHours),
        ("автовишка", VehicleUsageUnit.EngineHours),
        ("бетонозмішувач", VehicleUsageUnit.Kilometers),
        ("екскаватор", VehicleUsageUnit.EngineHours),
        ("екскаватор-навантажувач", VehicleUsageUnit.EngineHours),
        ("бульдозер", VehicleUsageUnit.EngineHours),
        ("фронтальний навантажувач", VehicleUsageUnit.EngineHours),
        ("автогрейдер", VehicleUsageUnit.EngineHours),
        ("каток", VehicleUsageUnit.EngineHours),
        ("трактор", VehicleUsageUnit.EngineHours),
    ];

    public async Task InitialiseAsync()
    {
        try
        {
            await dbContext.Database.MigrateAsync();
            await RestartJournalAsync();
            await EncryptPersonalDataAsync();
            await IndexDevicesAsync();
            await SeedAsync();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "An error occurred while initialising the database.");
            throw;
        }
    }

    /// <summary>
    /// Журнал синхронізації тримається на номерах транзакцій PostgreSQL, а після відновлення з копії в
    /// новому сервері вони починаються спочатку. Тоді старий журнал лише заважав би: стираємо його, і
    /// кожен телефон наступного разу отримає повний набір.
    /// </summary>
    private async Task RestartJournalAsync()
    {
        var current = await dbContext.CurrentSyncCursorAsync(CancellationToken.None);
        var horizon = await dbContext.SyncHorizons.SingleOrDefaultAsync();
        var newest = await dbContext.SyncChanges.MaxAsync(c => (long?)c.TransactionId) ?? 0;
        if (horizon is null || Math.Max(newest, horizon.PurgedThrough) <= current) return;

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        await dbContext.SyncChanges.ExecuteDeleteAsync();
        horizon.Restart(current);
        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();
        dbContext.ChangeTracker.Clear();
        logger.LogWarning("Базу відновлено з копії: журнал синхронізації почато заново.");
    }

    /// <summary>
    /// Пристрої, перенесені міграцією з users.fcm_token, ще без хеша ідентифікатора
    /// (ключ у базу не потрапляє): заповнюємо його.
    /// </summary>
    private async Task IndexDevicesAsync()
    {
        // Найсвіжіші сесії першими: якщо той самий ідентифікатор лежав у кількох
        // користувачів, лишається пристрій найсвіжішої сесії.
        var pending = await dbContext.UserDevices
            .Where(d => EF.Property<string?>(d, ApplicationDbContext.FcmLookup) == null)
            .OrderByDescending(d => dbContext.UserSessions
                .Where(s => s.Id == d.SessionId).Select(s => s.LastUsedAt).FirstOrDefault())
            .ToListAsync();
        if (pending.Count == 0) return;

        var seen = new HashSet<string>(await dbContext.UserDevices
            .Select(d => EF.Property<string?>(d, ApplicationDbContext.FcmLookup))
            .Where(l => l != null).Select(l => l!).ToListAsync());
        foreach (var device in pending.ToList())
        {
            if (seen.Add(dbContext.Protector.Lookup(device.FcmToken)))
                dbContext.Entry(device).Property(d => d.FcmToken).IsModified = true;
            else
            {
                dbContext.UserDevices.Remove(device);
                pending.Remove(device);
            }
        }

        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();
        logger.LogInformation("Проіндексовано пристрої для push: {Count}.", pending.Count);
    }

    /// <summary>
    /// Шифрує рядки, що були в базі до появи шифрування (SQL-міграція цього не
    /// вміє: ключ у базу не потрапляє), і перевіряє, що ключі ті самі.
    /// </summary>
    private async Task EncryptPersonalDataAsync()
    {
        var pending = await dbContext.Users.IgnoreQueryFilters()
            .Where(u => u.Email != null
                        && EF.Property<string?>(u, ApplicationDbContext.EmailLookup) == null)
            .ToListAsync();

        if (pending.Count > 0)
        {
            foreach (var user in pending)
            {
                dbContext.Entry(user).Property(u => u.Email).IsModified = true;
                dbContext.Entry(user).Property(u => u.FcmToken).IsModified = true;
            }

            // Один SaveChanges — одна транзакція: або всі рядки, або жоден.
            await dbContext.SaveChangesAsync();
            dbContext.ChangeTracker.Clear();
            logger.LogInformation("Зашифровано персональні дані користувачів: {Count}.", pending.Count);
        }

        // Із чужими ключами вхід мовчки перестав би працювати — краще не стартувати.
        var sample = await dbContext.Users.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => u.Email != null)
            .OrderBy(u => u.Id)
            .Select(u => new { u.Email, Lookup = EF.Property<string>(u, ApplicationDbContext.EmailLookup) })
            .FirstOrDefaultAsync();

        if (sample is not null && dbContext.Protector.Lookup(sample.Email!) != sample.Lookup)
            throw new InvalidOperationException(
                "Encryption:LookupKey не той, яким проіндексовано email у базі.");
    }

    /// <summary>
    /// Стартові дані для порожньої БД. Ідемпотентний: кожен запис додається лише
    /// якщо такого ще немає, тому метод безпечно виконувати на кожному старті.
    /// </summary>
    public async Task SeedAsync()
    {
        var createdSomething = false;

        createdSomething |= await SeedDictionaryAsync(
            dbContext.Roles, RoleNames.System, title => Role.New(title), r => r.Title);

        createdSomething |= await SeedDictionaryAsync(
            dbContext.ActionTypes, SystemEntries.ActionTypes, title => ActionType.New(title), a => a.Title);

        createdSomething |= await SeedDictionaryAsync(
            dbContext.PhotoTypes, SystemEntries.PhotoTypes, title => PhotoType.New(title), p => p.Title);

        createdSomething |= await SeedDictionaryAsync(
            dbContext.ToolStatuses, SystemEntries.ToolStatuses, title => ToolStatus.New(title), s => s.Title);

        createdSomething |= await SeedDictionaryAsync(
            dbContext.LocationTypes, LocationTypes, title => LocationType.New(title), t => t.Title);

        createdSomething |= await SeedDictionaryAsync(
            dbContext.ToolTypes, ToolTypes, title => ToolType.New(title), t => t.Title);

        createdSomething |= await SeedDictionaryAsync(
            dbContext.ToolSubtypes, ToolSubtypes, title => ToolSubtype.New(title), t => t.Title);

        createdSomething |= await SeedDictionaryAsync(
            dbContext.Brands, Brands, title => Brand.New(title), b => b.Title);

        createdSomething |= await SeedGenericModelsAsync();

        // ---- довідники техніки ----
        createdSomething |= await SeedDictionaryAsync(
            dbContext.VehicleBrands, VehicleBrands, title => VehicleBrand.New(title), b => b.Title);

        createdSomething |= await SeedDictionaryAsync(
            dbContext.VehicleStatuses, SystemEntries.VehicleStatuses, title => VehicleStatus.New(title), s => s.Title);

        createdSomething |= await SeedDictionaryAsync(
            dbContext.VehicleDocumentTypes, VehicleDocumentTypes,
            title => VehicleDocumentType.New(title), t => t.Title);

        createdSomething |= await SeedVehicleCategoriesAsync();
        createdSomething |= await SeedGenericVehicleModelsAsync();

        createdSomething |= await SeedCompanyWithOwnerAsync();
        createdSomething |= await SeedAppDeveloperAsync();

        if (createdSomething)
            logger.LogInformation("Стартові дані додано.");
    }

    // Без тенанта видно лише системні записи — саме їх тут і засіваємо.
    private async Task<bool> SeedDictionaryAsync<TEntity>(
        DbSet<TEntity> set,
        IEnumerable<string> titles,
        Func<string, TEntity> factory,
        Func<TEntity, string> titleOf)
        where TEntity : class
    {
        var existing = (await set.ToListAsync())
            .Select(titleOf)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = titles
            .Where(title => !existing.Contains(title.Trim().ToLower()))
            .Select(factory)
            .ToList();

        if (missing.Count == 0) return false;

        await set.AddRangeAsync(missing);
        await dbContext.SaveChangesAsync();

        logger.LogInformation("Додано {Count} записів у {Entity}.", missing.Count, typeof(TEntity).Name);
        return true;
    }

    /// <summary>
    /// Узагальнена ("службова") модель на кожну категорію: інструмент без
    /// розпізнаної моделі все одно має мати model_id (3НФ).
    /// </summary>
    private async Task<bool> SeedGenericModelsAsync()
    {
        var genericBrand = await dbContext.Brands.FirstOrDefaultAsync(b => b.Title == "generic");
        if (genericBrand is null) return false;

        var toolTypes = await dbContext.ToolTypes.ToListAsync();
        var existing = await dbContext.Models
            .Where(m => m.IsGeneric)
            .Select(m => m.ToolTypeId)
            .ToListAsync();

        var missing = toolTypes
            .Where(type => !existing.Contains(type.Id))
            .Select(type => Model.New($"{type.Title} (generic)", genericBrand.Id, type.Id, isGeneric: true))
            .ToList();

        if (missing.Count == 0) return false;

        await dbContext.Models.AddRangeAsync(missing);
        await dbContext.SaveChangesAsync();

        logger.LogInformation("Додано {Count} узагальнених моделей.", missing.Count);
        return true;
    }

    /// <summary>Категорії техніки разом з одиницею напрацювання.</summary>
    private async Task<bool> SeedVehicleCategoriesAsync()
    {
        var existing = (await dbContext.VehicleCategories.ToListAsync())
            .Select(c => c.Title)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = VehicleCategories
            .Where(c => !existing.Contains(c.Title))
            .Select(c => VehicleCategory.New(c.Title, c.Unit))
            .ToList();

        if (missing.Count == 0) return false;

        await dbContext.VehicleCategories.AddRangeAsync(missing);
        await dbContext.SaveChangesAsync();

        logger.LogInformation("Додано {Count} категорій техніки.", missing.Count);
        return true;
    }

    /// <summary>
    /// Узагальнена модель на кожну категорію техніки: одиниця без точної
    /// моделі все одно мусить мати vehicle_model_id.
    /// </summary>
    private async Task<bool> SeedGenericVehicleModelsAsync()
    {
        var genericBrand = await dbContext.VehicleBrands.FirstOrDefaultAsync(b => b.Title == "generic");
        if (genericBrand is null) return false;

        var categories = await dbContext.VehicleCategories.ToListAsync();
        var existing = await dbContext.VehicleModels
            .Where(m => m.IsGeneric)
            .Select(m => m.VehicleCategoryId)
            .ToListAsync();

        var missing = categories
            .Where(category => !existing.Contains(category.Id))
            .Select(category => VehicleModel.New(
                $"{category.Title} (generic)", genericBrand.Id, category.Id, isGeneric: true))
            .ToList();

        if (missing.Count == 0) return false;

        await dbContext.VehicleModels.AddRangeAsync(missing);
        await dbContext.SaveChangesAsync();

        logger.LogInformation("Додано {Count} узагальнених моделей техніки.", missing.Count);
        return true;
    }

    /// <summary>
    /// Перша компанія, її власник і склад за замовчуванням.
    /// Створюється лише коли в базі ще немає жодного користувача.
    /// Дані беруться з конфігурації (секція Seed), інакше — значення нижче.
    /// </summary>
    private async Task<bool> SeedCompanyWithOwnerAsync()
    {
        // Фільтр тенанта на старті порожній (немає JWT), тож читаємо без нього.
        var anyUser = await dbContext.Users.IgnoreQueryFilters().AnyAsync();
        if (anyUser) return false;

        var adminRole = await dbContext.Roles.FirstOrDefaultAsync(r => r.Title == RoleNames.Owner);
        if (adminRole is null)
        {
            logger.LogWarning("Роль owner відсутня — користувача не створено.");
            return false;
        }

        var email = configuration["Seed:AdminEmail"] ?? "admin@toolsnap.local";
        // Типового пароля немає: інакше кожна нова база мала б загальновідомий вхід.
        var password = configuration["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:AdminPassword не задано — першу компанію не створено.");
            return false;
        }
        var fullName = configuration["Seed:AdminFullName"] ?? "Адміністратор";
        var companyName = configuration["Seed:CompanyName"] ?? "ToolSnap";

        var company = Company.New(companyName);
        await dbContext.Companies.AddAsync(company);
        await dbContext.SaveChangesAsync();

        // Компанія, створена налаштуванням сервера, одразу має оплачений рік.
        await dbContext.Subscriptions.AddAsync(
            Domain.Models.Subscriptions.Subscription.New(company.Id, DateTime.UtcNow.AddYears(1)));

        var admin = User.New(fullName, email, adminRole.Id, password, isActive: true);
        admin.CompanyId = company.Id;
        await dbContext.Users.AddAsync(admin);

        // Склад за замовчуванням, щоб видача/повернення мали куди прив'язатись.
        var warehouseType = await dbContext.LocationTypes.FirstOrDefaultAsync(t => t.Title == SystemEntries.Warehouse);
        if (warehouseType is not null)
        {
            var warehouse = Location.New(
                "Головний склад",
                warehouseType.Id,
                address: null,
                latitude: 50.4501,
                longitude: 30.5234,
                isActive: true);
            warehouse.CompanyId = company.Id;
            await dbContext.Locations.AddAsync(warehouse);
        }

        await dbContext.SaveChangesAsync();

        logger.LogInformation(
            "Створено компанію '{Company}' і її власника (пошта й пароль з конфігурації Seed).",
            companyName);

        return true;
    }
    /// <summary>
    /// Обліковий запис розробника застосунку — лише з конфігурації сервера
    /// (Seed:AppDeveloperEmail і Seed:AppDeveloperPassword). Живе в окремій
    /// службовій компанії, тому даних інших компаній не бачить.
    /// </summary>
    private async Task<bool> SeedAppDeveloperAsync()
    {
        var email = configuration["Seed:AppDeveloperEmail"]?.Trim().ToLower();
        var password = configuration["Seed:AppDeveloperPassword"];
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password)) return false;

        var role = await dbContext.Roles.FirstAsync(r => r.Title == RoleNames.AppDeveloper);

        var existing = await dbContext.UsersByEmail(email).FirstOrDefaultAsync();
        if (existing is not null)
        {
            // Наявний обліковий запис компанії не перетворюється на розробника.
            if (existing.RoleId != role.Id)
                logger.LogError(
                    "Seed:AppDeveloperEmail уже належить користувачу компанії — роль розробника не призначено.");
            return false;
        }

        var company = await dbContext.Companies.FirstOrDefaultAsync(c => c.Name == SystemCompanyName);
        if (company is null)
        {
            company = Company.New(SystemCompanyName);
            await dbContext.Companies.AddAsync(company);
            await dbContext.SaveChangesAsync();
        }

        var developer = User.New("App Developer", email, role.Id, password, isActive: true);
        developer.CompanyId = company.Id;
        await dbContext.Users.AddAsync(developer);
        await dbContext.SaveChangesAsync();

        logger.LogInformation("Створено обліковий запис розробника застосунку.");
        return true;
    }
}
