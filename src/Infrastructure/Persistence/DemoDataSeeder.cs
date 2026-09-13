using Application.Common.Interfaces;
using Domain.Models.DetectedTools;
using Domain.Models.Files;
using Domain.Models.Locations;
using Domain.Models.PhotoSessions;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolInfo;
using Domain.Models.ToolLiabilities;
using Domain.Models.ToolPhotos;
using Domain.Models.Tools;
using Domain.Models.ToolTransfers;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Persistence;

/// <summary>
/// Демонстраційні дані для ручної перевірки всіх функцій панелі: працівники,
/// локації, інструмент із фото, видачі (активні, прострочені, повернуті),
/// передачі, матеріальна відповідальність, а також техніка з закріпленнями,
/// зчіпками, ТО, документами й заправками.
///
/// Вмикається прапорцем конфігурації <c>Seed:DemoData</c> (типово вимкнено).
/// Ідемпотентний: якщо інструмент у базі вже є, повторно нічого не додає,
/// тому перезапуск сервера дані не дублює.
/// </summary>
public class DemoDataSeeder(
    ILogger<DemoDataSeeder> logger,
    ApplicationDbContext dbContext,
    IFileStorage fileStorage,
    IConfiguration configuration)
{
    private const string EnabledKey = "Seed:DemoData";
    private const string DemoOwnerEmail = "owner@toolsnap.local";

    // Дати рахуємо від «зараз», щоб прострочення й ТО «на підході» лишались
    // правдоподібними скільки б часу не минуло від першого запуску.
    private readonly DateTime _now = DateTime.UtcNow;

    private readonly Random _random = new(20260913);

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (!configuration.GetValue(EnabledKey, false))
        {
            logger.LogInformation("Демо-дані вимкнено ({Key}=false).", EnabledKey);
            return;
        }

        // Маркер «демо вже додано» — демо-власник. Саме він, а не «будь-який
        // інструмент»: база з кількома створеними вручну записами теж має
        // отримати демо-набір, а повторний запуск — ні.
        // Фільтр тенанта на старті порожній (немає JWT) — читаємо без нього.
        if (await dbContext.Users.IgnoreQueryFilters()
                .AnyAsync(u => u.Email == DemoOwnerEmail, cancellationToken))
        {
            logger.LogInformation("Демо-дані вже додано раніше — пропускаємо.");
            return;
        }

        // Компанію беремо від адміністратора, а не першу-ліпшу з таблиці:
        // після міграції багатокомпанійності в базі лежить ще й «Default
        // Company» з backfill. Демо-дані, записані в неї, адміністратор не
        // побачив би взагалі — фільтр тенанта відсіює чужу компанію.
        var adminEmail = configuration["Seed:AdminEmail"] ?? "admin@toolsnap.local";

        var admin = await dbContext.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Email == adminEmail, cancellationToken);

        var companyId = admin?.CompanyId
                        ?? (await dbContext.Companies.IgnoreQueryFilters()
                            .FirstOrDefaultAsync(cancellationToken))?.Id;

        if (companyId is null)
        {
            logger.LogWarning("Компанії немає — демо-дані не додано.");
            return;
        }

        logger.LogInformation("Додаємо демо-дані для компанії {Company}…", companyId);

        var users = await SeedUsersAsync(companyId.Value, cancellationToken);
        var locations = await SeedLocationsAsync(companyId.Value, cancellationToken);
        var tools = await SeedToolsAsync(companyId.Value, cancellationToken);
        await SeedToolHistoryAsync(companyId.Value, users, locations, tools, cancellationToken);
        var vehicles = await SeedVehiclesAsync(companyId.Value, cancellationToken);
        await SeedFleetHistoryAsync(companyId.Value, users, locations, vehicles, cancellationToken);

        logger.LogInformation(
            "Демо-дані додано: {Users} працівників, {Tools} інструментів, {Vehicles} одиниць техніки.",
            users.Count, tools.Count, vehicles.Count);
    }

    // ---- працівники ---------------------------------------------------------

    private async Task<List<User>> SeedUsersAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var password = configuration["Seed:DemoPassword"] ?? "REDACTED";

        var roles = await dbContext.Roles.ToListAsync(cancellationToken);
        var ownerRole = roles.First(r => r.Title == "owner");
        var workerRole = roles.First(r => r.Title == "worker");

        var people = new (string FullName, string Email, Domain.Models.Roles.RoleId Role)[]
        {
            ("Олена Ковальчук", "owner@toolsnap.local", ownerRole.Id),
            ("Андрій Мельник", "melnyk@toolsnap.local", workerRole.Id),
            ("Сергій Бондаренко", "bondarenko@toolsnap.local", workerRole.Id),
            ("Ігор Ткаченко", "tkachenko@toolsnap.local", workerRole.Id),
            ("Павло Гриценко", "hrytsenko@toolsnap.local", workerRole.Id),
        };

        var created = new List<User>();

        foreach (var (fullName, email, roleId) in people)
        {
            var user = User.New(fullName, email, roleId, password, isActive: true);
            user.CompanyId = companyId;
            created.Add(user);
        }

        await dbContext.Users.AddRangeAsync(created, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        // Адміністратор із базового сидера теж бере участь в історії.
        var admin = await dbContext.Users.IgnoreQueryFilters()
            .FirstAsync(u => u.Email == (configuration["Seed:AdminEmail"] ?? "admin@toolsnap.local"),
                cancellationToken);

        created.Add(admin);
        return created;
    }

    // ---- локації ------------------------------------------------------------

    private async Task<List<Location>> SeedLocationsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var types = await dbContext.LocationTypes.ToListAsync(cancellationToken);
        var warehouseType = types.First(t => t.Title == "склад");
        var siteType = types.First(t => t.Title == "об'єкт");

        var definitions = new (string Name, Domain.Models.Locations.LocationTypeId Type, string Address, double Lat, double Lon)[]
        {
            ("Склад №2 «Троєщина»", warehouseType.Id, "вул. Милославська, 31", 50.5150, 30.6050),
            ("Об'єкт: ЖК River Park", siteType.Id, "Дніпровська набережна, 18", 50.4300, 30.5800),
            ("Об'єкт: Подільський міст", siteType.Id, "Гавань, Рибальський півострів", 50.4790, 30.5310),
            ("Об'єкт: обхідна М-06", siteType.Id, "Житомирська траса, 21 км", 50.3900, 30.4200),
            ("Об'єкт: ТРЦ «Лівобережний»", siteType.Id, "просп. Соборності, 2", 50.4460, 30.6000),
        };

        var created = definitions
            .Select(d =>
            {
                var location = Location.New(d.Name, d.Type, d.Address, d.Lat, d.Lon, isActive: true);
                location.CompanyId = companyId;
                return location;
            })
            .ToList();

        await dbContext.Locations.AddRangeAsync(created, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        // Головний склад створює базовий сидер — додаємо його до списку.
        var existing = await dbContext.Locations.IgnoreQueryFilters()
            .Where(l => l.CompanyId == companyId && !created.Select(c => c.Id).Contains(l.Id))
            .ToListAsync(cancellationToken);

        created.AddRange(existing);
        return created;
    }

    // ---- інструмент ---------------------------------------------------------

    private async Task<List<Tool>> SeedToolsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var toolTypes = await dbContext.ToolTypes.ToListAsync(cancellationToken);
        var brands = await dbContext.Brands.ToListAsync(cancellationToken);
        var statuses = await dbContext.ToolStatuses.ToListAsync(cancellationToken);

        var subtypes = await dbContext.ToolSubtypes.ToListAsync(cancellationToken);

        var bosch = brands.First(b => b.Title == "bosch");
        var makita = brands.First(b => b.Title == "makita");
        var dewalt = brands.First(b => b.Title == "dewalt");

        var available = statuses.First(s => s.Title == "доступний");
        var inUse = statuses.First(s => s.Title == "використовується");
        var service = statuses.First(s => s.Title == "на обслуговуванні");
        var lost = statuses.First(s => s.Title == "втрачений");

        // Конкретні моделі поверх узагальнених, які створює базовий сидер.
        // Кожна має тип (що це) і підтип (чим працює).
        var modelPlans = new (string Title, Domain.Models.ToolInfo.BrandId Brand, string Type, string Subtype)[]
        {
            ("bosch gsb 18v-55", bosch.Id, "дриль", "електричний"),
            ("bosch gws 750-125", bosch.Id, "болгарка", "електричний"),
            ("makita hp488d", makita.Id, "дриль", "електричний"),
            ("makita hr2470", makita.Id, "перфоратор", "електричний"),
            ("dewalt dcd778", dewalt.Id, "шуруповерт", "електричний"),
            ("makita ea3203s", makita.Id, "пила", "бензиновий"),
            ("makita em2650lh", makita.Id, "тример", "бензиновий"),
            ("dewalt dwht51054", dewalt.Id, "молоток", "ручний"),
            ("bosch professional set 40", bosch.Id, "викрутка", "ручний"),
        };

        var models = modelPlans
            .Select(plan => Model.New(
                plan.Title,
                plan.Brand,
                toolTypes.First(t => t.Title == plan.Type).Id,
                isGeneric: false,
                toolSubtypeId: subtypes.First(t => t.Title == plan.Subtype).Id))
            .ToArray();

        await dbContext.Models.AddRangeAsync(models, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        var definitions = new (string Model, string Serial, decimal Price, Domain.Models.ToolInfo.ToolStatusId Status)[]
        {
            ("bosch gsb 18v-55", "BSH-18055-0012", 7400m, available.Id),
            ("bosch gsb 18v-55", "BSH-18055-0013", 7400m, inUse.Id),
            ("bosch gws 750-125", "BSH-750125-0041", 3200m, available.Id),
            ("bosch gws 750-125", "BSH-750125-0042", 3200m, service.Id),
            ("makita hp488d", "MKT-488D-1180", 5900m, inUse.Id),
            ("makita hp488d", "MKT-488D-1181", 5900m, available.Id),
            ("makita hr2470", "MKT-2470-0335", 8600m, inUse.Id),
            ("dewalt dcd778", "DWT-778-2204", 6800m, available.Id),
            ("dewalt dcd778", "DWT-778-2205", 6800m, lost.Id),
            ("makita ea3203s", "MKT-3203-0077", 11200m, available.Id),
            ("makita em2650lh", "MKT-2650-0091", 9400m, inUse.Id),
            ("dewalt dwht51054", "DWT-51054-0501", 890m, available.Id),
            ("dewalt dwht51054", "DWT-51054-0502", 890m, available.Id),
            ("bosch professional set 40", "BSH-SET40-0009", 2450m, service.Id),
        };

        var frontPhotoType = await dbContext.PhotoTypes.FirstAsync(p => p.Title == "front", cancellationToken);

        var tools = new List<Tool>();
        var index = 0;

        foreach (var definition in definitions)
        {
            var model = models.First(m => m.Title == definition.Model);
            var tool = Tool.New(model.Id, definition.Status, definition.Serial, definition.Price);
            tool.CompanyId = companyId;

            // Каталог накопичувався поступово — рознесемо дати створення.
            dbContext.Entry(tool).Property(nameof(Tool.CreatedAt)).CurrentValue =
                _now.AddDays(-180 + index * 7);

            tools.Add(tool);
            index++;
        }

        await dbContext.Tools.AddRangeAsync(tools, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        // Фото інструмента: картки в панелі показують саме їх.
        foreach (var (tool, position) in tools.Select((t, i) => (t, i)))
        {
            var file = await StoreImageAsync(
                ToolPhoto.StoragePrefix(tool.Id),
                $"{tool.SerialNumber ?? "tool"}.bmp",
                position,
                cancellationToken);

            var photo = ToolPhoto.New(tool.Id, frontPhotoType.Id, file.Id);
            await dbContext.ToolPhotos.AddAsync(photo, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return tools;
    }

    // ---- видачі, передачі, відповідальність ---------------------------------

    private async Task SeedToolHistoryAsync(
        Guid companyId,
        List<User> users,
        List<Location> locations,
        List<Tool> tools,
        CancellationToken cancellationToken)
    {
        var workers = users.Where(u => u.Email != DemoOwnerEmail).ToList();
        var warehouse = PickWarehouse(locations);
        var sites = locations.Where(l => l.Name.StartsWith("Об'єкт")).ToList();

        // Активні видачі: одна з терміном у майбутньому, одна прострочена,
        // одна без терміну — щоб побачити всі стани «Наявність».
        var plans = new (int ToolIndex, int WorkerIndex, int TakenDaysAgo, int? DueInDays, int? ReturnedDaysAgo, bool Damaged)[]
        {
            (1, 0, 6, 5, null, false),        // на руках, термін ще не настав
            (4, 1, 21, -7, null, false),      // прострочено (термін минув)
            (6, 2, 3, null, null, false),     // на руках без терміну
            (10, 3, 12, 10, null, false),     // на руках, термін ще не настав
            (0, 0, 60, 45, 40, false),        // повернуто вчасно
            (2, 1, 95, 80, 75, false),        // повернуто вчасно
            (5, 2, 48, 30, 25, false),        // повернуто вчасно
            (7, 3, 30, 20, 14, true),         // повернуто з пошкодженням
            (8, 1, 120, 100, 90, false),      // інструмент згодом втрачено
        };

        var assignments = new List<ToolAssignment>();
        var liabilities = new List<ToolLiability>();

        foreach (var plan in plans)
        {
            var tool = tools[plan.ToolIndex];
            var worker = workers[plan.WorkerIndex % workers.Count];
            var site = sites[plan.ToolIndex % sites.Count];
            var takenAt = _now.AddDays(-plan.TakenDaysAgo);

            // Видача фіксується фото-сесією з детекцією — саме її фото
            // показує екран історії інструмента.
            var takenDetection = await CreateDetectionAsync(
                companyId, tool, site, "take", takenAt, cancellationToken);

            var assignment = ToolAssignment.New(
                takenDetection.Id,
                tool.Id,
                worker.Id,
                site.Id,
                takenAt,
                plan.DueInDays.HasValue ? takenAt.AddDays(plan.DueInDays.Value) : null);

            var liability = ToolLiability.New(assignment.Id, worker.Id, tool.Price);

            if (plan.ReturnedDaysAgo.HasValue)
            {
                var returnedAt = _now.AddDays(-plan.ReturnedDaysAgo.Value);

                var returnedDetection = await CreateDetectionAsync(
                    companyId, tool, warehouse, "return", returnedAt, cancellationToken);

                assignment.Return(warehouse.Id, returnedDetection.Id);

                // Return() ставить «зараз» — повертаємо подію в минуле.
                dbContext.Entry(assignment).Property(nameof(ToolAssignment.ReturnedAt)).CurrentValue = returnedAt;

                if (plan.Damaged)
                {
                    liability.MarkDamaged(tool.Price * 0.4m, "Тріщина корпусу, потребує ремонту");
                }
                else if (tool.SerialNumber == "DWT-778-2205")
                {
                    liability.MarkLost(tool.Price, "Не повернуто з об'єкта, складено акт");
                }
                else
                {
                    liability.CloseAsReturned();
                }
            }

            assignments.Add(assignment);
            liabilities.Add(liability);
        }

        await dbContext.ToolAssignments.AddRangeAsync(assignments, cancellationToken);
        await dbContext.ToolLiabilities.AddRangeAsync(liabilities, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        // Передачі між працівниками: усі три стани життєвого циклу.
        var active = assignments.Where(a => a.ReturnedAt == null).ToList();

        var transfers = new List<ToolTransfer>();

        var pending = ToolTransfer.New(active[0].Id, active[0].UserId, workers[2].Id);
        dbContext.Entry(pending).Property(nameof(ToolTransfer.InitiatedAt)).CurrentValue = _now.AddDays(-1);
        transfers.Add(pending);

        var accepted = ToolTransfer.New(active[1].Id, active[1].UserId, workers[3 % workers.Count].Id);
        accepted.Accept();
        dbContext.Entry(accepted).Property(nameof(ToolTransfer.InitiatedAt)).CurrentValue = _now.AddDays(-9);
        dbContext.Entry(accepted).Property(nameof(ToolTransfer.RespondedAt)).CurrentValue = _now.AddDays(-9).AddHours(3);
        transfers.Add(accepted);

        var rejected = ToolTransfer.New(active[2].Id, active[2].UserId, workers[0].Id);
        rejected.Reject();
        dbContext.Entry(rejected).Property(nameof(ToolTransfer.InitiatedAt)).CurrentValue = _now.AddDays(-2);
        dbContext.Entry(rejected).Property(nameof(ToolTransfer.RespondedAt)).CurrentValue = _now.AddDays(-2).AddHours(1);
        transfers.Add(rejected);

        await dbContext.ToolTransfers.AddRangeAsync(transfers, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Фото-сесія + фото + розпізнаний інструмент на момент події.
    /// </summary>
    private async Task<DetectedTool> CreateDetectionAsync(
        Guid companyId,
        Tool tool,
        Location location,
        string actionTypeTitle,
        DateTime happenedAt,
        CancellationToken cancellationToken)
    {
        var actionType = await dbContext.ActionTypes.FirstAsync(a => a.Title == actionTypeTitle, cancellationToken);

        var session = PhotoSession.New(location.Latitude, location.Longitude, actionType.Id);
        session.CompanyId = companyId;
        session.CreatedAt = happenedAt;

        await dbContext.PhotoSessions.AddAsync(session, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        // Два кадри на сесію — панель уміє їх гортати.
        for (var shot = 0; shot < 2; shot++)
        {
            var file = await StoreImageAsync(
                PhotoForDetection.StoragePrefix(session.Id),
                $"{actionTypeTitle}-{shot + 1}.bmp",
                tool.SerialNumber?.Length + shot ?? shot,
                cancellationToken);

            var photo = PhotoForDetection.New(session.Id, file.Id);
            await dbContext.PhotosForDetection.AddAsync(photo, cancellationToken);
        }

        var model = await dbContext.Models.FirstAsync(m => m.Id == tool.ModelId, cancellationToken);

        var detected = DetectedTool.New(
            session.Id,
            model.Id,
            typeText: null,
            brandText: null,
            modelText: model.Title,
            serialNumber: tool.SerialNumber,
            confidence: 0.82f + (float)_random.NextDouble() * 0.17f,
            redFlagged: false);

        await dbContext.DetectedTools.AddAsync(detected, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return detected;
    }

    // ---- техніка ------------------------------------------------------------

    private async Task<List<Vehicle>> SeedVehiclesAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var categories = await dbContext.VehicleCategories.ToListAsync(cancellationToken);
        var brands = await dbContext.VehicleBrands.ToListAsync(cancellationToken);
        var statuses = await dbContext.VehicleStatuses.ToListAsync(cancellationToken);

        var working = statuses.First(s => s.Title == "в роботі");
        var maintenance = statuses.First(s => s.Title == "на то");
        var repair = statuses.First(s => s.Title == "в ремонті");
        var idle = statuses.First(s => s.Title == "простій");

        var definitions = new (string Model, string Brand, string Category, string Plate, string Vin, int Year, decimal Price, Domain.Models.Vehicles.VehicleStatusId Status)[]
        {
            ("man tgs 33.400", "man", "самоскид", "AA 1247 OP", "WMA06XZZ8KM641201", 2019, 2650000m, working.Id),
            ("scania r450", "scania", "сідловий тягач", "AA 5512 KM", "YS2R4X20005412330", 2020, 3120000m, working.Id),
            ("generic напівпричіп", "generic", "напівпричіп", "AA 9930 XX", "SHF00000000112233", 2018, 780000m, working.Id),
            ("volvo fmx 460", "volvo", "вантажівка", "AA 3308 EH", "YV2ASG0A8LB123456", 2021, 2980000m, working.Id),
            ("mercedes-benz sprinter 316", "mercedes-benz", "бус", "AA 7741 BI", "WDB9066331S123987", 2020, 1150000m, working.Id),
            ("jcb 3cx", "jcb", "екскаватор-навантажувач", "AA 2264 CT", "JCB3CX00K02512345", 2017, 2240000m, maintenance.Id),
            ("caterpillar 320d", "caterpillar", "екскаватор", "AA 6183 HP", "CAT0320DKMEX01234", 2016, 3450000m, repair.Id),
            ("ford transit", "ford", "фургон", "AA 4409 MK", "WF0XXXTTGXKY12345", 2019, 890000m, idle.Id),
        };

        var models = new List<VehicleModel>();

        foreach (var definition in definitions.DistinctBy(d => d.Model))
        {
            var brand = brands.First(b => b.Title == definition.Brand);
            var category = categories.First(c => c.Title == definition.Category);
            models.Add(VehicleModel.New(definition.Model, brand.Id, category.Id));
        }

        await dbContext.VehicleModels.AddRangeAsync(models, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        var frontPhotoType = await dbContext.PhotoTypes.FirstAsync(p => p.Title == "front", cancellationToken);

        var vehicles = new List<Vehicle>();
        var index = 0;

        foreach (var definition in definitions)
        {
            var model = models.First(m => m.Title == definition.Model);

            var vehicle = Vehicle.New(
                model.Id,
                definition.Status,
                definition.Plate,
                definition.Vin,
                definition.Year,
                definition.Price);

            vehicle.CompanyId = companyId;

            dbContext.Entry(vehicle).Property(nameof(Vehicle.CreatedAt)).CurrentValue =
                _now.AddDays(-300 + index * 21);

            vehicles.Add(vehicle);
            index++;
        }

        await dbContext.Vehicles.AddRangeAsync(vehicles, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var (vehicle, position) in vehicles.Select((v, i) => (v, i)))
        {
            var file = await StoreImageAsync(
                VehiclePhoto.StoragePrefix(vehicle.Id),
                $"{vehicle.PlateNumber?.Replace(" ", "") ?? "vehicle"}.bmp",
                position + 3,
                cancellationToken);

            await dbContext.VehiclePhotos.AddAsync(
                VehiclePhoto.New(vehicle.Id, frontPhotoType.Id, file.Id), cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return vehicles;
    }

    private async Task SeedFleetHistoryAsync(
        Guid companyId,
        List<User> users,
        List<Location> locations,
        List<Vehicle> vehicles,
        CancellationToken cancellationToken)
    {
        var workers = users.Where(u => u.Email != DemoOwnerEmail).ToList();
        var adminEmail = configuration["Seed:AdminEmail"] ?? "admin@toolsnap.local";
        var admin = users.FirstOrDefault(u => u.Email == adminEmail) ?? users[0];
        var warehouse = PickWarehouse(locations);
        var sites = locations.Where(l => l.Name.StartsWith("Об'єкт")).ToList();

        // --- закріплення ---
        var assignmentPlans = new (int VehicleIndex, int WorkerIndex, int TakenDaysAgo, int? DueInDays, int? ReturnedDaysAgo)[]
        {
            (0, 0, 14, 30, null),
            (1, 1, 40, 21, null),   // прострочене закріплення
            (3, 2, 5, null, null),
            (4, 3, 70, 40, 35),
            (7, 0, 120, 60, 55),
        };

        var assignments = new List<VehicleAssignment>();

        foreach (var plan in assignmentPlans)
        {
            var takenAt = _now.AddDays(-plan.TakenDaysAgo);
            var site = sites[plan.VehicleIndex % sites.Count];

            var assignment = VehicleAssignment.New(
                vehicles[plan.VehicleIndex].Id,
                workers[plan.WorkerIndex % workers.Count].Id,
                site.Id,
                plan.DueInDays.HasValue ? takenAt.AddDays(plan.DueInDays.Value) : null);

            dbContext.Entry(assignment).Property(nameof(VehicleAssignment.TakenAt)).CurrentValue = takenAt;

            if (plan.ReturnedDaysAgo.HasValue)
            {
                assignment.Return(warehouse.Id);
                dbContext.Entry(assignment).Property(nameof(VehicleAssignment.ReturnedAt)).CurrentValue =
                    _now.AddDays(-plan.ReturnedDaysAgo.Value);
            }

            assignments.Add(assignment);
        }

        await dbContext.VehicleAssignments.AddRangeAsync(assignments, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        // --- передачі техніки ---
        var activeAssignments = assignments.Where(a => a.ReturnedAt == null).ToList();

        var vehiclePending = VehicleTransfer.New(
            activeAssignments[0].Id, activeAssignments[0].UserId, workers[2 % workers.Count].Id);
        dbContext.Entry(vehiclePending).Property(nameof(VehicleTransfer.InitiatedAt)).CurrentValue = _now.AddDays(-1);

        var vehicleAccepted = VehicleTransfer.New(
            activeAssignments[1].Id, activeAssignments[1].UserId, workers[3 % workers.Count].Id);
        vehicleAccepted.Accept();
        dbContext.Entry(vehicleAccepted).Property(nameof(VehicleTransfer.InitiatedAt)).CurrentValue = _now.AddDays(-11);
        dbContext.Entry(vehicleAccepted).Property(nameof(VehicleTransfer.RespondedAt)).CurrentValue = _now.AddDays(-11).AddHours(2);

        await dbContext.VehicleTransfers.AddRangeAsync(
            [vehiclePending, vehicleAccepted], cancellationToken);

        // --- зчіпки: тягач + напівпричіп ---
        var activeCoupling = VehicleCoupling.New(vehicles[1].Id, vehicles[2].Id);
        dbContext.Entry(activeCoupling).Property(nameof(VehicleCoupling.CoupledAt)).CurrentValue = _now.AddDays(-16);

        var pastCoupling = VehicleCoupling.New(vehicles[0].Id, vehicles[2].Id);
        pastCoupling.Uncouple();
        dbContext.Entry(pastCoupling).Property(nameof(VehicleCoupling.CoupledAt)).CurrentValue = _now.AddDays(-60);
        dbContext.Entry(pastCoupling).Property(nameof(VehicleCoupling.UncoupledAt)).CurrentValue = _now.AddDays(-45);

        await dbContext.VehicleCouplings.AddRangeAsync([activeCoupling, pastCoupling], cancellationToken);

        // --- ТО і ремонт (частина «на підході», щоб було видно на дашборді) ---
        var maintenancePlans = new (int VehicleIndex, VehicleMaintenanceKind Kind, int DaysAgo, decimal Cost, int Usage, string Note, int NextInDays)[]
        {
            (0, VehicleMaintenanceKind.Scheduled, 45, 18400m, 214500, "ТО-2, заміна фільтрів і мастила", 60),
            (1, VehicleMaintenanceKind.Replacement, 20, 32600m, 388000, "Заміна гальмівних колодок", 20),
            (3, VehicleMaintenanceKind.Inspection, 12, 2400m, 96200, "Діагностика ходової", 90),
            (5, VehicleMaintenanceKind.Scheduled, 8, 15900m, 6420, "ТО по мотогодинах", 14),
            (6, VehicleMaintenanceKind.Repair, 4, 88500m, 9310, "Ремонт гідроциліндра стріли", 120),
            (4, VehicleMaintenanceKind.Scheduled, 100, 7300m, 142300, "Планове ТО", 25),
        };

        var maintenance = maintenancePlans
            .Select(plan => VehicleMaintenance.New(
                vehicles[plan.VehicleIndex].Id,
                plan.Kind,
                _now.AddDays(-plan.DaysAgo),
                plan.Cost,
                plan.Usage,
                plan.Note,
                _now.AddDays(plan.NextInDays),
                plan.Usage + 15000,
                admin.Id))
            .ToList();

        await dbContext.VehicleMaintenance.AddRangeAsync(maintenance, cancellationToken);

        // --- документи: частина спливає найближчим часом ---
        var documentTypes = await dbContext.VehicleDocumentTypes.ToListAsync(cancellationToken);
        var osago = documentTypes.First(t => t.Title == "осцпв");
        var techPassport = documentTypes.First(t => t.Title == "техпаспорт");

        var documents = new List<VehicleDocument>();

        foreach (var (vehicle, position) in vehicles.Select((v, i) => (v, i)))
        {
            // Кожній третій одиниці — поліс, що спливає у межах місяця.
            var expiresInDays = position % 3 == 0 ? 12 + position : 210 + position;

            documents.Add(VehicleDocument.New(
                vehicle.Id,
                osago.Id,
                $"ОСЦПВ-{700100 + position}",
                _now.AddDays(-365 + position),
                _now.AddDays(expiresInDays)));

            documents.Add(VehicleDocument.New(
                vehicle.Id,
                techPassport.Id,
                $"СХ{200450 + position}",
                _now.AddDays(-900),
                null));
        }

        await dbContext.VehicleDocuments.AddRangeAsync(documents, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        // --- заправки: підтверджені й ті, що чекають підтвердження ---
        var fuelPlans = new (int VehicleIndex, int WorkerIndex, FuelKind Kind, decimal Liters, decimal Amount, int DaysAgo, int Usage, bool Approved)[]
        {
            (0, 0, FuelKind.Diesel, 320m, 18240m, 3, 215900, true),
            (0, 0, FuelKind.Diesel, 280m, 16100m, 18, 213100, true),
            (1, 1, FuelKind.Diesel, 410m, 23370m, 2, 389400, false),
            (1, 1, FuelKind.AdBlue, 40m, 1680m, 9, 388900, true),
            (3, 2, FuelKind.Diesel, 260m, 14820m, 1, 97100, false),
            (4, 3, FuelKind.Petrol, 55m, 3135m, 6, 143050, true),
            (5, 0, FuelKind.Diesel, 190m, 10830m, 11, 6480, true),
            (6, 1, FuelKind.Diesel, 300m, 17100m, 5, 9360, false),
        };

        foreach (var plan in fuelPlans)
        {
            var vehicle = vehicles[plan.VehicleIndex];

            var receipt = await StoreImageAsync(
                $"fuel/{vehicle.Id.Value}",
                $"receipt-{plan.DaysAgo}.bmp",
                plan.VehicleIndex + plan.WorkerIndex,
                cancellationToken);

            var log = FuelLog.New(
                vehicle.Id,
                workers[plan.WorkerIndex % workers.Count].Id,
                plan.Kind,
                plan.Liters,
                plan.Amount,
                receipt.Id,
                _now.AddDays(-plan.DaysAgo),
                plan.Usage,
                note: null);

            if (plan.Approved)
                log.Approve(admin.Id);

            await dbContext.FuelLogs.AddAsync(log, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Склад для повернень: спершу «Головний склад» базового сидера, інакше
    /// будь-яка локація, що не є об'єктом, інакше перша наявна.
    /// </summary>
    private static Location PickWarehouse(List<Location> locations)
        => locations.FirstOrDefault(l => l.Name.StartsWith("Головний"))
           ?? locations.FirstOrDefault(l => !l.Name.StartsWith("Об'єкт"))
           ?? locations[0];

    // ---- файли --------------------------------------------------------------

    /// <summary>
    /// Записує згенероване зображення у сховище та реєструє його у files.
    /// Реальних фото в репозиторії немає, тому кожен запис отримує власну
    /// кольорову плашку — цього досить, щоб перевірити весь шлях
    /// «завантаження → віддача з токеном → показ у панелі».
    /// </summary>
    private async Task<StoredFile> StoreImageAsync(
        string prefix,
        string originalName,
        int colorSeed,
        CancellationToken cancellationToken)
    {
        var bytes = CreateBitmap(colorSeed);

        var file = StoredFile.New(prefix, originalName, "image/bmp", bytes.Length);

        await dbContext.Files.AddAsync(file, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        using var stream = new MemoryStream(bytes);
        await fileStorage.UploadAsync(stream, file.StorageKey, cancellationToken);

        return file;
    }

    /// <summary>
    /// Найпростіший коректний BMP (24 біти, без стиснення): заголовок і
    /// пікселі. Формат обрано тому, що його можна зібрати вручну, без
    /// сторонніх бібліотек кодування зображень.
    /// </summary>
    private static byte[] CreateBitmap(int colorSeed)
    {
        const int width = 120;
        const int height = 80;
        const int headerSize = 54;

        var rowSize = width * 3; // 360 кратне 4 — доповнення рядків не потрібне
        var pixelDataSize = rowSize * height;
        var buffer = new byte[headerSize + pixelDataSize];

        // BITMAPFILEHEADER
        buffer[0] = (byte)'B';
        buffer[1] = (byte)'M';
        WriteInt32(buffer, 2, buffer.Length);
        WriteInt32(buffer, 10, headerSize);

        // BITMAPINFOHEADER
        WriteInt32(buffer, 14, 40);
        WriteInt32(buffer, 18, width);
        WriteInt32(buffer, 22, height);
        buffer[26] = 1; // площини
        buffer[28] = 24; // біт на піксель
        WriteInt32(buffer, 34, pixelDataSize);
        WriteInt32(buffer, 38, 2835);
        WriteInt32(buffer, 42, 2835);

        // Колір виводимо з seed — так кожна картка має власний відтінок.
        var hue = (colorSeed * 47) % 360;
        var (r, g, b) = HueToRgb(hue);

        for (var y = 0; y < height; y++)
        {
            // Нижня третина темніша — плашка не виглядає повністю плоскою.
            var shade = y < height / 3 ? 0.65 : 1.0;

            for (var x = 0; x < width; x++)
            {
                var offset = headerSize + y * rowSize + x * 3;
                buffer[offset] = (byte)(b * shade);     // BMP зберігає BGR
                buffer[offset + 1] = (byte)(g * shade);
                buffer[offset + 2] = (byte)(r * shade);
            }
        }

        return buffer;
    }

    private static void WriteInt32(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)(value & 0xFF);
        buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
        buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
        buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
    }

    /// <summary>Відтінок → RGB (насиченість і яскравість фіксовані).</summary>
    private static (int R, int G, int B) HueToRgb(int hue)
    {
        var sector = hue / 60 % 6;
        var f = hue % 60 / 60.0;

        const int max = 210;
        const int min = 70;
        var rise = (int)(min + (max - min) * f);
        var fall = (int)(max - (max - min) * f);

        return sector switch
        {
            0 => (max, rise, min),
            1 => (fall, max, min),
            2 => (min, max, rise),
            3 => (min, fall, max),
            4 => (rise, min, max),
            _ => (max, min, fall),
        };
    }
}
