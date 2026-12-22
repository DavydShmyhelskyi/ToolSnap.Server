using Application.Common.Interfaces;
using Domain.Models.Damage;
using Domain.Models.Evidence;
using Domain.Models.DetectedTools;
using Domain.Models.Files;
using Domain.Models.Locations;
using Domain.Models.Modules;
using Domain.Models.PhotoSessions;
using Domain.Models.Rentals;
using Domain.Models.Roles;
using Domain.Models.Subscriptions;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolInfo;
using Domain.Models.ToolLiabilities;
using Domain.Models.ToolPhotos;
using Domain.Models.Tools;
using Domain.Models.ToolTransfers;
using Domain.Models.Users;
using Domain.Models.Vehicles;
using Domain.Models.WorkReports;
using Domain.Models.WorkTime;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Showcase;

/// <summary>
/// Приклади для презентації: три місяці роботи вигаданої будівельної компанії. Усе створюється
/// в компанії, яку передав <see cref="ShowcaseService"/>; спільні довідники лише читаються.
/// Дати рахуються від «зараз», тож прострочення й плани завжди виглядають свіжими.
/// </summary>
public class ShowcaseSeeder(ApplicationDbContext db, IFileStorage storage)
{
    public const string Warehouse = "Головний склад";

    private const int HistoryDays = 90;

    private readonly DateTime _now = DateTime.UtcNow;

    // Сталий початок: після кожного скидання картина та сама.
    private readonly Random _random = new(20261222);

    private Guid _company;

    public async Task SeedAsync(Guid companyId, CancellationToken ct)
    {
        _company = companyId;
        db.Subscriptions.Add(Subscription.New(companyId, _now.AddYears(10)));
        foreach (var module in ModuleNames.All)
            db.CompanyModules.Add(CompanyModule.New(companyId, module, null));

        var people = await PeopleAsync(ct);
        var places = await PlacesAsync(ct);
        var tools = await ToolsAsync(ct);
        await db.SaveChangesAsync(ct);

        await ToolHistoryAsync(people, places, tools, ct);
        await db.SaveChangesAsync(ct);

        await FleetAsync(people, places, ct);
        await db.SaveChangesAsync(ct);

        WorkTime(people, places);
        await WorkReportsAsync(people, places, tools, ct);
        await RentalsAsync(people, tools, ct);
        await db.SaveChangesAsync(ct);
    }

    private sealed record People(User Owner, IReadOnlyList<User> Workers);

    private sealed record Places(Location Main, Location Second, IReadOnlyList<Location> Sites);

    private sealed record DemoTool(Tool Tool, Model Model, string Photo, bool Free);

    // ---- люди й місця ---------------------------------------------------------

    private async Task<People> PeopleAsync(CancellationToken ct)
    {
        var roles = await db.Roles.ToListAsync(ct);
        var ownerRole = roles.First(r => r.Title == RoleNames.Owner).Id;
        var workerRole = roles.First(r => r.Title == "worker").Id;

        // Увійти під цими людьми не можна: пароль випадковий і ніде не зберігається.
        User Person(string name, RoleId role, double? lat = null, double? lon = null)
        {
            var user = User.New(name, null, role, Guid.NewGuid().ToString("N"), isActive: true);
            user.CompanyId = _company;
            user.SetLogins($"show-{Guid.NewGuid():N}"[..24], null);
            if (lat is not null) user.UpdateLocation(lon, lat);
            db.Users.Add(user);
            return user;
        }

        var owner = Person("Олена Ковальчук", ownerRole);
        List<User> workers =
        [
            Person("Андрій Мельник", workerRole, 50.4310, 30.5790),
            Person("Сергій Бондаренко", workerRole, 50.4793, 30.5322),
            Person("Ігор Ткаченко", workerRole, 50.3904, 30.4212),
            Person("Марія Шевчук", workerRole, 50.4463, 30.6011),
            Person("Дмитро Лисенко", workerRole, 50.4498, 30.5241),
            Person("Павло Гриценко", workerRole)
        ];
        await Task.CompletedTask;
        return new People(owner, workers);
    }

    private async Task<Places> PlacesAsync(CancellationToken ct)
    {
        var types = await db.LocationTypes.ToListAsync(ct);
        var store = types.First(t => t.Title == "склад").Id;
        var site = types.First(t => t.Title == "об'єкт").Id;

        Location Place(string name, LocationTypeId type, string address, double lat, double lon)
        {
            var place = Location.New(name, type, address, lat, lon, isActive: true);
            place.CompanyId = _company;
            db.Locations.Add(place);
            return place;
        }

        return new Places(
            Place(Warehouse, store, "вул. Складська, 1", 50.4501, 30.5234),
            Place("Склад «Троєщина»", store, "вул. Милославська, 31", 50.5150, 30.6050),
            [
                Place("ЖК «River Park»", site, "Дніпровська набережна, 18", 50.4300, 30.5800),
                Place("Подільський міст", site, "Рибальський півострів", 50.4790, 30.5310),
                Place("Обхідна М-06", site, "Житомирська траса, 21 км", 50.3900, 30.4200),
                Place("ТРЦ «Лівобережний»", site, "просп. Соборності, 2", 50.4460, 30.6000)
            ]);
    }

    // ---- інструменти ----------------------------------------------------------

    private async Task<List<DemoTool>> ToolsAsync(CancellationToken ct)
    {
        var types = await db.ToolTypes.ToListAsync(ct);
        var subtypes = await db.ToolSubtypes.ToListAsync(ct);
        var brands = await db.Brands.Where(b => b.CompanyId == null).ToListAsync(ct);
        var statuses = await db.ToolStatuses.ToListAsync(ct);
        var front = (await db.PhotoTypes.ToListAsync(ct)).First(p => p.Title == "front").Id;

        // Модель, тип, чим працює, фото, ціна, скільки штук.
        (string Title, string Type, string Power, string Photo, decimal Price, int Count)[] plan =
        [
            ("black+decker cd121", "дриль", "електричний", "drill", 4200m, 4),
            ("black+decker bdcdc18", "шуруповерт", "електричний", "screwdriver", 3600m, 4),
            ("makita hr2811", "перфоратор", "електричний", "hammerdrill", 8600m, 4),
            ("bosch gws 12v-76", "болгарка", "електричний", "grinder", 4100m, 4),
            ("oleo-mac gs 370", "пила", "бензиновий", "chainsaw", 11200m, 2),
            ("makita 5008mg", "пила", "електричний", "saw", 7600m, 4),
            ("stanley fatmax", "молоток", "ручний", "hammer", 890m, 4)
        ];

        var available = statuses.First(s => s.Title == Domain.Models.SystemEntries.ToolAvailable).Id;
        ToolStatusId Marked(int index) => statuses.First(s =>
            s.Title == Domain.Models.SystemEntries.BlockedToolStatuses[index]).Id;

        var tools = new List<DemoTool>();
        foreach (var item in plan)
        {
            var brand = brands.FirstOrDefault(b => item.Title.StartsWith(b.Title + " ", StringComparison.Ordinal));
            if (brand is null)
            {
                brand = Brand.New(item.Title.Split(' ')[0]);
                brand.CompanyId = _company;
                db.Brands.Add(brand);
                brands.Add(brand);
            }

            var model = Model.New(item.Title, brand.Id, types.First(t => t.Title == item.Type).Id,
                toolSubtypeId: subtypes.FirstOrDefault(s => s.Title == item.Power)?.Id);
            // Власна модель компанії: спільного довідника презентація не змінює.
            model.CompanyId = _company;
            db.Models.Add(model);

            for (var i = 0; i < item.Count; i++)
            {
                var number = tools.Count + 1;
                // Кілька позначок, щоб було видно всі стани.
                var status = number switch
                {
                    6 => Marked(0),
                    15 => Marked(0),
                    18 => Marked(1),
                    24 => Marked(2),
                    _ => available
                };
                var tool = Tool.New(model.Id, status, $"{item.Title[..3].ToUpperInvariant()}-{1000 + number * 7}",
                    item.Price);
                tool.CompanyId = _company;
                if (number == 1) tool.SetNickname("Червоний", "Червоний корпус, синя стрічка на руків'ї", true);
                db.Tools.Add(tool);
                db.Entry(tool).Property(nameof(Tool.CreatedAt)).CurrentValue = _now.AddDays(-HistoryDays - number);

                if (await StoreAsync(ToolPhoto.StoragePrefix(tool.Id), item.Photo, ct) is { } file)
                    db.ToolPhotos.Add(ToolPhoto.New(tool.Id, front, file.Id));
                tools.Add(new DemoTool(tool, model, item.Photo, status == available));
            }
        }

        return tools;
    }

    // ---- видачі, передачі, пошкодження -----------------------------------------

    private async Task ToolHistoryAsync(People people, Places places, List<DemoTool> tools, CancellationToken ct)
    {
        var actions = await db.ActionTypes.ToListAsync(ct);
        var take = actions.First(a => a.Title == "take").Id;
        var giveBack = actions.First(a => a.Title == "return").Id;

        async Task<DetectedTool> DetectAsync(DemoTool item, Location place, ActionTypeId action, DateTime at,
            User by, string? photo = null)
        {
            var session = PhotoSession.New(place.Latitude, place.Longitude, action);
            session.CompanyId = _company;
            session.CreatedAt = at;
            session.UserId = by.Id.Value;
            session.UsedAt = at;
            db.PhotoSessions.Add(session);
            // Фото — лише для останніх місяців: решта історії обійдеться без копій файлів.
            if (at > _now.AddDays(-45)
                && await StoreAsync(PhotoForDetection.StoragePrefix(session.Id), photo ?? item.Photo, ct) is { } file)
                db.PhotosForDetection.Add(PhotoForDetection.New(session.Id, file.Id));

            var detected = DetectedTool.New(session.Id, item.Model.Id, null, null, item.Model.Title,
                item.Tool.SerialNumber, 0.84f + (float)_random.NextDouble() * 0.15f, redFlagged: false);
            db.DetectedTools.Add(detected);
            return detected;
        }

        // Доказ дії зв'язує її з фото: за ним репорт показує знімки «до» й «після».
        void Prove(ToolAssignment assignment, DetectedTool detected, string evidenceAction, DateTime at)
        {
            if (at <= _now.AddDays(-45)) return;
            db.ActionEvidence.Add(new ActionEvidence
            {
                CompanyId = _company,
                SubjectType = AttentionSubjects.ToolAssignment,
                SubjectId = assignment.Id.Value,
                Action = evidenceAction,
                UserId = assignment.UserId.Value,
                PhotoSessionId = detected.PhotoSessionId.Value,
                ClientAt = at,
                ReceivedAt = at
            });
        }

        var active = new List<ToolAssignment>();
        var index = 0;
        foreach (var item in tools.Where(t => t.Free))
        {
            index++;
            // Кожен інструмент ходить по руках: узяли, кілька днів попрацювали, повернули.
            var day = -HistoryDays + _random.Next(0, 9);
            while (day < -4)
            {
                var worker = people.Workers[_random.Next(people.Workers.Count)];
                var site = places.Sites[_random.Next(places.Sites.Count)];
                var takenAt = Workday(day, 7, 9);
                var days = _random.Next(1, 7);
                var returnedAt = Workday(day + days, 16, 18);
                if (returnedAt > _now.AddDays(-1)) break;

                var took = await DetectAsync(item, site, take, takenAt, worker);
                var gave = await DetectAsync(item, places.Main, giveBack, returnedAt, worker);
                var assignment = ToolAssignment.New(took.Id,
                    item.Tool.Id, worker.Id, site.Id, takenAt, takenAt.AddDays(7));
                assignment.Return(places.Main.Id, gave.Id, returnedAt);
                Prove(assignment, took, EvidenceActions.Take, takenAt);
                Prove(assignment, gave, EvidenceActions.Return, returnedAt);
                var liability = ToolLiability.New(assignment.Id, worker.Id, item.Tool.Price);
                liability.CloseAsReturned();
                db.ToolAssignments.Add(assignment);
                db.ToolLiabilities.Add(liability);
                day += days + _random.Next(1, 9);
            }

            // Половина зараз на об'єктах: з терміном, без нього й дві прострочені.
            if (index % 2 != 0) continue;
            var holder = people.Workers[index / 2 % people.Workers.Count];
            var place = places.Sites[index / 2 % places.Sites.Count];
            var since = Workday(-3, 8, 9);
            DateTime? due = index switch
            {
                4 or 10 => _now.AddDays(-1),
                _ when index % 4 == 0 => _now.AddDays(3),
                _ => null
            };
            var picked = await DetectAsync(item, place, take, since, holder);
            var open = ToolAssignment.New(picked.Id, item.Tool.Id, holder.Id, place.Id, since, due);
            Prove(open, picked, EvidenceActions.Take, since);
            active.Add(open);
            db.ToolAssignments.Add(open);
            db.ToolLiabilities.Add(ToolLiability.New(open.Id, holder.Id, item.Tool.Price));
        }

        // Пошкоджений під час роботи: фото «до» й «після», борг за рішенням адміністратора.
        var broken = tools.First(t => t.Photo == "drill" && t.Free);
        var careless = people.Workers[1];
        var from = Workday(-2, 8, 8);
        var until = Workday(-2, 17, 17);
        if (active.All(a => a.ToolId != broken.Tool.Id))
        {
            var before = await DetectAsync(broken, places.Sites[1], take, from, careless);
            var damaged = ToolAssignment.New(before.Id,
                broken.Tool.Id, careless.Id, places.Sites[1].Id, from, null);
            var after = await DetectAsync(broken, places.Main, giveBack, until, careless, "drill-damaged");
            damaged.Return(places.Main.Id, after.Id, until);
            Prove(damaged, before, EvidenceActions.Take, from);
            Prove(damaged, after, EvidenceActions.Return, until);
            damaged.MarkDamaged("Тріснув корпус біля патрона");
            var debt = ToolLiability.New(damaged.Id, careless.Id, broken.Tool.Price);
            debt.MarkDamaged(1200m, "Тріснув корпус, заміна");
            db.ToolAssignments.Add(damaged);
            db.ToolLiabilities.Add(debt);
            db.DamageReports.Add(new DamageReport
            {
                CompanyId = _company,
                ToolId = broken.Tool.Id.Value,
                AssignmentId = damaged.Id.Value,
                ResponsibleUserId = careless.Id.Value,
                ReportedByUserId = careless.Id.Value,
                Stage = DamageStages.Return,
                Type = DamageTypes.ToolDamage,
                Severity = DamageSeverities.Partial,
                Description = "Тріснув корпус біля патрона",
                OccurredAt = until,
                ReportedAt = until,
                PhotoSessionId = after.PhotoSessionId.Value,
                Status = DamageStatuses.Repair,
                RepairCost = 1200m,
                Payer = DamagePayers.Worker,
                Amount = 1200m,
                DecidedAt = until.AddHours(1),
                DecidedByUserId = people.Owner.Id.Value,
                LiabilityId = debt.Id.Value
            });
        }

        // Один запит на передачу чекає відповіді, один уже прийнято.
        if (active.Count > 2)
        {
            User Other(ToolAssignment a) => people.Workers.First(w => w.Id != a.UserId);
            var pending = ToolTransfer.New(active[0].Id, active[0].UserId, Other(active[0]).Id);
            db.ToolTransfers.Add(pending);
            db.Entry(pending).Property(nameof(ToolTransfer.InitiatedAt)).CurrentValue = _now.AddHours(-2);
            var rejected = ToolTransfer.New(active[2].Id, active[2].UserId, Other(active[2]).Id);
            rejected.Reject();
            db.ToolTransfers.Add(rejected);
            db.Entry(rejected).Property(nameof(ToolTransfer.InitiatedAt)).CurrentValue = _now.AddDays(-1);
        }
    }

    // ---- техніка ---------------------------------------------------------------

    private async Task FleetAsync(People people, Places places, CancellationToken ct)
    {
        var categories = await db.VehicleCategories.Where(c => c.CompanyId == null).ToListAsync(ct);
        var brands = await db.VehicleBrands.Where(b => b.CompanyId == null).ToListAsync(ct);
        var statuses = await db.VehicleStatuses.ToListAsync(ct);
        var documentTypes = await db.VehicleDocumentTypes.Where(d => d.CompanyId == null).ToListAsync(ct);
        var front = (await db.PhotoTypes.ToListAsync(ct)).First(p => p.Title == "front").Id;

        (string Model, string Brand, string Category, string Plate, int Year, decimal Price, string Status, string Photo,
            int Usage)[] plan =
        [
            ("краз 256б1", "краз", "самоскид", "AA 1247 OP", 1989, 480000m, "в роботі", "dumptruck", 214500),
            ("hino 500", "hino", "сідловий тягач", "AA 5512 KM", 2020, 2120000m, "в роботі", "tractorunit", 188000),
            ("generic напівпричіп", "generic", "напівпричіп", "AA 9930 XX", 2018, 780000m, "в роботі", "trailer", 0),
            ("mitsubishi fuso", "mitsubishi", "вантажівка", "AA 3308 EH", 2014, 1480000m, "в роботі", "truck", 296200),
            ("mercedes-benz sprinter 316", "mercedes-benz", "бус", "AA 7741 BI", 2020, 1150000m, "в роботі", "van", 142300),
            ("jcb 3cx", "jcb", "екскаватор-навантажувач", "AA 2264 CT", 2017, 2240000m, "на то", "backhoe", 6420),
            ("caterpillar 320", "caterpillar", "екскаватор", "AA 6183 HP", 2021, 4450000m, "в ремонті", "excavator", 2310),
            ("ford transit", "ford", "фургон", "AA 4409 MK", 2019, 890000m, "простій", "transit", 118700)
        ];

        var vehicles = new List<Vehicle>();
        foreach (var item in plan)
        {
            var brand = brands.FirstOrDefault(b => b.Title == item.Brand);
            if (brand is null)
            {
                brand = VehicleBrand.New(item.Brand);
                brand.CompanyId = _company;
                db.VehicleBrands.Add(brand);
                brands.Add(brand);
            }

            var model = VehicleModel.New(item.Model, brand.Id,
                categories.First(c => c.Title == item.Category).Id);
            model.CompanyId = _company;
            db.VehicleModels.Add(model);
            // Номери кузова навмисно несправжні.
            var vehicle = Vehicle.New(model.Id, statuses.First(s => s.Title == item.Status).Id, item.Plate,
                $"DEMO{vehicles.Count + 1:D13}", item.Year, item.Price);
            vehicle.CompanyId = _company;
            db.Vehicles.Add(vehicle);
            vehicles.Add(vehicle);
            if (await StoreAsync(VehiclePhoto.StoragePrefix(vehicle.Id), item.Photo, ct) is { } file)
                db.VehiclePhotos.Add(VehiclePhoto.New(vehicle.Id, front, file.Id));

            foreach (var (type, days) in new[] { ("осцпв", vehicles.Count % 3 == 0 ? 12 : 200), ("техпаспорт", 0) })
                if (documentTypes.FirstOrDefault(d => d.Title == type) is { } document)
                    db.VehicleDocuments.Add(VehicleDocument.New(vehicle.Id, document.Id,
                        $"ДЕМО-{vehicles.Count:D3}", _now.AddDays(-160), days == 0 ? null : _now.AddDays(days)));
        }

        VehicleAssignment Give(int vehicle, int worker, int daysAgo, int? dueIn, int? returnedAgo)
        {
            var taken = Workday(-daysAgo, 7, 8);
            var item = VehicleAssignment.New(vehicles[vehicle].Id, people.Workers[worker].Id, places.Sites[worker % 4].Id,
                dueIn is null ? null : _now.AddDays(dueIn.Value));
            db.VehicleAssignments.Add(item);
            db.Entry(item).Property(nameof(VehicleAssignment.TakenAt)).CurrentValue = taken;
            if (returnedAgo is { } back)
            {
                item.Return(places.Main.Id);
                db.Entry(item).Property(nameof(VehicleAssignment.ReturnedAt)).CurrentValue = Workday(-back, 17, 18);
            }

            return item;
        }

        var dump = Give(0, 0, 12, 10, null);
        Give(1, 1, 20, -2, null);
        Give(3, 2, 5, null, null);
        Give(4, 3, 60, null, 31);
        Give(7, 4, 45, null, 20);

        var handover = VehicleTransfer.New(dump.Id, dump.UserId, people.Workers[2].Id);
        db.VehicleTransfers.Add(handover);
        db.Entry(handover).Property(nameof(VehicleTransfer.InitiatedAt)).CurrentValue = _now.AddHours(-5);

        var coupling = VehicleCoupling.New(vehicles[1].Id, vehicles[2].Id);
        db.VehicleCouplings.Add(coupling);
        db.Entry(coupling).Property(nameof(VehicleCoupling.CoupledAt)).CurrentValue = _now.AddDays(-20);

        (int Vehicle, VehicleMaintenanceKind Kind, int DaysAgo, decimal Cost, string Note, int NextIn)[] service =
        [
            (0, VehicleMaintenanceKind.Scheduled, 45, 18400m, "ТО-2, заміна фільтрів і мастила", 45),
            (1, VehicleMaintenanceKind.Replacement, 20, 32600m, "Заміна гальмівних колодок", 20),
            (5, VehicleMaintenanceKind.Scheduled, 8, 15900m, "ТО за мотогодинами", 14),
            (6, VehicleMaintenanceKind.Repair, 4, 88500m, "Ремонт гідроциліндра стріли", 120)
        ];
        foreach (var item in service)
            db.VehicleMaintenance.Add(VehicleMaintenance.New(vehicles[item.Vehicle].Id, item.Kind,
                _now.AddDays(-item.DaysAgo), item.Cost, plan[item.Vehicle].Usage, item.Note,
                _now.AddDays(item.NextIn), plan[item.Vehicle].Usage + 15000, people.Owner.Id));

        // Пальне за три місяці — для графіка витрат; останні дві заправки чекають підтвердження.
        for (var i = 0; i < 26; i++)
        {
            var target = new[] { 0, 1, 3, 4, 5 }[i % 5];
            var liters = 60 + _random.Next(4, 34) * 10;
            if (await StoreAsync($"fuel/{vehicles[target].Id.Value}", "receipt", ct) is not { } receipt) break;
            var log = FuelLog.New(vehicles[target].Id, people.Workers[i % people.Workers.Count].Id, FuelKind.Diesel,
                liters, liters * 57m, receipt.Id, _now.AddDays(-1 - i * 3.4), plan[target].Usage - i * 40, null);
            if (i > 1) log.Approve(people.Owner.Id);
            db.FuelLogs.Add(log);
        }
    }

    // ---- модулі ----------------------------------------------------------------

    private void WorkTime(People people, Places places)
    {
        for (var day = -30; day < 0; day++)
        {
            var date = _now.AddDays(day);
            if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            foreach (var (worker, index) in people.Workers.Select((w, i) => (w, i)))
            {
                if (_random.Next(10) == 0) continue;
                var place = places.Sites[index % places.Sites.Count];
                var start = Workday(day, 6, 7);
                var shift = WorkShift.Start(worker.Id, place.Id, start, place.Latitude, place.Longitude,
                    WorkShiftSources.Phone, null);
                shift.StartBreak(start.AddHours(4)).End(start.AddHours(4.75));
                shift.End(start.AddHours(8 + _random.NextDouble() * 2), place.Latitude, place.Longitude);
                db.WorkShifts.Add(shift);
            }
        }
    }

    private async Task WorkReportsAsync(People people, Places places, List<DemoTool> tools, CancellationToken ct)
    {
        (int Worker, int Site, int DaysAgo, string Note, string[] Photos, string Status)[] plan =
        [
            (0, 0, 0, "Змонтовано електрощит на 3-му поверсі, лінії підписано", ["electric"], WorkReportStatuses.Submitted),
            (1, 1, 1, "Підчищено зварні шви огорожі, готово до фарбування", ["metalwork"], WorkReportStatuses.Submitted),
            (2, 2, 2, "Знято старий асфальт, ділянка 40 м²", ["roadwork"], WorkReportStatuses.NeedsInfo),
            (3, 3, 4, "Розвантажено щебінь, проїзд огороджено", ["site"], WorkReportStatuses.Accepted),
            (4, 0, 6, "Котлован: вивезено 120 м³ ґрунту", ["digging", "excavator"], WorkReportStatuses.Accepted)
        ];
        foreach (var item in plan)
        {
            var place = places.Sites[item.Site];
            var report = WorkReport.New(people.Workers[item.Worker].Id, place.Id, null,
                item.DaysAgo == 0 ? _now.AddHours(-1) : Workday(-item.DaysAgo, 14, 16), item.Note,
                place.Latitude, place.Longitude);
            foreach (var photo in item.Photos)
                if (await StoreAsync(WorkReport.StoragePrefix(report.Id), photo, ct) is { } file)
                    report.AddPhoto(file.Id);
            report.AddTool(tools[item.Worker].Tool.Id);
            if (WorkReportStatuses.IsReview(item.Status))
                report.Review(item.Status, people.Owner.Id, report.OccurredAt.AddHours(2));
            db.WorkReports.Add(report);
            if (item.Status == WorkReportStatuses.NeedsInfo)
                db.WorkReportComments.Add(WorkReportComment.New(report.Id, people.Owner.Id,
                    "Додайте, будь ласка, фото з рівнем"));
        }
    }

    private async Task RentalsAsync(People people, List<DemoTool> tools, CancellationToken ct)
    {
        // Для оренди беремо вільні інструменти: виданий працівникові в оренду не йде.
        var held = db.ChangeTracker.Entries<ToolAssignment>().Select(e => e.Entity)
            .Where(a => a.ReturnedAt is null).Select(a => a.ToolId).ToHashSet();
        var free = tools.Where(t => t.Free && !held.Contains(t.Tool.Id)).Skip(3).Take(4).ToList();
        if (free.Count < 4) return;

        async Task RentAsync(string client, DemoTool item, decimal price, int startedAgo, int dueIn, int? returnedAgo)
        {
            var renter = Renter.New(client, null, null);
            renter.CompanyId = _company;
            db.Renters.Add(renter);
            var starts = Workday(-startedAgo, 9, 10);
            var rental = Rental.New(_company, renter.Id, people.Owner.Id, starts, _now.AddDays(dueIn), 3000m, null);
            var position = rental.AddItem(item.Tool.Id, price);
            position.HandOver(starts, (await StoreAsync(Rental.StoragePrefix(rental.Id), item.Photo, ct))?.Id);
            rental.AddPayment(3000m, RentalPaymentKinds.DepositIn, starts, people.Owner.Id, null);
            if (returnedAgo is { } back)
            {
                var at = Workday(-back, 15, 16);
                position.Return(at, false, null,
                    (await StoreAsync(Rental.StoragePrefix(rental.Id), item.Photo, ct))?.Id);
                rental.AddPayment(rental.Charge(at), RentalPaymentKinds.Final, at, people.Owner.Id, null);
                rental.AddPayment(3000m, RentalPaymentKinds.DepositOut, at, people.Owner.Id, null);
                rental.Close(at);
            }

            db.Rentals.Add(rental);
        }

        await RentAsync("ТОВ «Будмайстер»", free[0], 450m, 4, 3, null);
        await RentAsync("ФОП Савчук", free[1], 320m, 9, -1, null);
        await RentAsync("ТОВ «Євроремонт»", free[2], 280m, 24, -18, 17);
        await RentAsync("ФОП Савчук", free[3], 500m, 15, -10, 11);
    }

    // ---- допоміжне -------------------------------------------------------------

    /// <summary>Момент робочого дня за стільки днів, між двома годинами.</summary>
    private DateTime Workday(int daysFromNow, int fromHour, int toHour) =>
        DateTime.SpecifyKind(_now.Date.AddDays(daysFromNow), DateTimeKind.Utc)
            .AddHours(fromHour).AddMinutes(_random.Next(0, Math.Max(1, (toHour - fromHour) * 60)));

    /// <summary>Копія фото з набору; <c>null</c> — такого фото немає, запис лишається без нього.</summary>
    private async Task<StoredFile?> StoreAsync(string prefix, string photo, CancellationToken ct)
    {
        await using var source = typeof(ShowcaseSeeder).Assembly.GetManifestResourceStream($"showcase/{photo}.jpg");
        if (source is null) return null;
        var file = StoredFile.New(prefix, $"{photo}.jpg", "image/jpeg", source.Length);
        db.Files.Add(file);
        await storage.UploadAsync(source, file.StorageKey, ct);
        return file;
    }
}
