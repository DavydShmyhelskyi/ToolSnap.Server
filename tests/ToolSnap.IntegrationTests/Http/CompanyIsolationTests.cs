using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Api.DTOs;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using Xunit.Abstractions;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>
/// Компанія Б викликає кожен маршрут з ідентифікаторами компанії А й
/// нічого не бачить і не змінює. Компанія А — з демонстраційними даними, щоб
/// у ній були записи всіх видів.
/// </summary>
[Collection(ApiCollection.Name)]
public partial class CompanyIsolationTests(ApiFactory factory, ITestOutputHelper output)
{

    /// <summary>Списки, з яких збираються ідентифікатори й знімок даних компанії.</summary>
    private static readonly string[] Lists =
    [
        "users", "tools", "locations", "tool-assignments", "tool-transfers", "tool-photos",
        "tool-valuations/liabilities", "photo-sessions", "photos-for-detection", "detected-tools",
        "vehicles", "vehicle-assignments", "vehicle-transfers", "vehicle-couplings",
        "vehicle-maintenance", "vehicle-documents", "vehicle-photos", "fuel-logs"
    ];

    /// <summary>
    /// Маршрути з ідентифікатором у адресі. Тіло правильне за формою, щоб запит
    /// дійшов до перевірки доступу, а не впав на валідації. <c>@x</c> —
    /// ідентифікатор виду x.
    /// </summary>
    private static readonly (string Method, string Route, string? Body)[] ById =
    [
        ("GET", "users/{id}", null),
        ("GET", "users/{id}/sessions", null),
        ("DELETE", "users/{id}/sessions/{sessionId}", null),
        ("PUT", "users/{id}", """{"fullName":"Intruder","email":"intruder@itest.local"}"""),
        ("DELETE", "users/{id}", null),
        ("PATCH", "users/{id}/confirm-email", null),
        ("PATCH", "users/{id}/activate", null),
        ("PATCH", "users/{id}/deactivate", null),
        ("POST", "users/{id}/reset-password", null),
        ("PATCH", "users/{id}/change-password", """{"currentPassword":"Passw0rd-itest","newPassword":"Passw0rd-new1"}"""),
        ("PATCH", "users/{id}/fcm-token", """{"fcmToken":"intruder-token"}"""),
        ("GET", "users/{id}/email-change", null),
        ("POST", "users/{id}/email-change", """{"newEmail":"intruder@itest.local","currentPassword":"Passw0rd-itest"}"""),
        ("POST", "users/{id}/email-change/resend", null),
        ("DELETE", "users/{id}/email-change", null),
        ("GET", "tools/{id}", null),
        ("PUT", "tools/{id}", """{"serialNumber":"intruder","price":1}"""),
        ("DELETE", "tools/{id}", null),
        ("PATCH", "tools/{id}/change-status", """{"toolStatusId":"@toolStatus"}"""),
        ("GET", "tools/not-returned/user/{userId}", null),
        ("GET", "tools/not-returned/user/{userId}/search?toolTypeId=@toolType", null),
        ("GET", "locations/{id}", null),
        ("PUT", "locations/{id}", """{"name":"intruder","locationTypeId":"@systemLocationType","latitude":1,"longitude":1}"""),
        ("DELETE", "locations/{id}", null),
        ("PATCH", "locations/{id}/activate", null),
        ("PATCH", "locations/{id}/deactivate", null),
        ("GET", "tool-assignments/{id}", null),
        ("PATCH", "tool-assignments/{id}/cancel", """{"reason":"чуже"}"""),
        ("PATCH", "tool-assignments/{id}/return", """{"returnedLocationId":"@ownLocation","returnedDetectedToolId":"@ownDetected"}"""),
        ("PATCH", "tool-assignments/{id}/due", """{"dueAt":"2099-01-01T00:00:00Z"}"""),
        ("GET", "tool-assignments/{id}/damage-photo", null),
        ("POST", "tool-assignments/{id}/damage-photo", "form:"),
        ("GET", "tool-assignments/user/{userId}", null),
        ("GET", "tool-assignments/user/{userId}/tool/{toolId}/search", null),
        ("GET", "tool-assignments/user/{userId}/tool/{toolId}/search-active", null),
        ("GET", "tool-transfers/{id}", null),
        ("GET", "tool-transfers/tool/{toolId}", null),
        ("GET", "tool-transfers/initiated-by/{userId}", null),
        ("GET", "tool-transfers/pending/to/{userId}", null),
        ("GET", "tool-transfers/received-by/{userId}", null),
        ("PATCH", "tool-transfers/{id}/accept", """{"responderUserId":"@ownUser"}"""),
        ("PATCH", "tool-transfers/{id}/reject", """{"responderUserId":"@ownUser"}"""),
        ("PATCH", "tool-transfers/{id}/cancel", """{"initiatorUserId":"@ownUser"}"""),
        ("GET", "tool-photos/{id}", null),
        ("DELETE", "tool-photos/{id}", null),
        ("GET", "tool-photos/file?toolId=@tool&photoTypeTitle=front", null),
        ("GET", "tool-photos/tool/{toolId}/files", null),
        ("GET", "tool-photos/tool/{toolId}/cover", null),
        ("GET", "photo-sessions/{id}", null),
        ("DELETE", "photo-sessions/{id}", null),
        ("GET", "photos-for-detection/{id}", null),
        ("DELETE", "photos-for-detection/{id}", null),
        ("GET", "photos-for-detection/session/{sessionId}/files", null),
        ("POST", "photos-for-detection/detect/{sessionId}", null),
        ("GET", "detected-tools/{id}", null),
        ("DELETE", "detected-tools/{id}", null),
        ("GET", "tool-valuations/worker/{userId}", null),
        ("GET", "tool-valuations/worker/{userId}/debt", null),
        ("GET", "tool-valuations/worker/{userId}/liabilities", null),
        ("GET", "tool-valuations/liabilities/tool/{toolId}", null),
        ("GET", "tool-valuations/liabilities/worker/{userId}", null),
        ("GET", "tool-valuations/liabilities/worker/{userId}/open", null),
        ("GET", "tool-valuations/liabilities/worker/{userId}/debts", null),
        ("POST", "tool-valuations/liabilities/{id}/claim", "form:description=intruder"),
        ("GET", "tool-valuations/liabilities/{id}/claim/receipt", null),
        ("PATCH", "tool-valuations/liabilities/{id}/claim/reject", """{"note":"x"}"""),
        ("PUT", "tool-valuations/liabilities/{id}", """{"compensationAmount":1}"""),
        ("DELETE", "tool-valuations/liabilities/{id}", null),
        ("PATCH", "tool-valuations/liabilities/{id}/reject-damage", """{"note":"x"}"""),
        ("PATCH", "tool-valuations/liabilities/{id}/damaged", """{"compensationAmount":1}"""),
        ("PATCH", "tool-valuations/liabilities/{id}/lost", """{"compensationAmount":1}"""),
        ("PATCH", "tool-valuations/liabilities/{id}/compensate", """{"amount":1}"""),
        ("PATCH", "tool-valuations/liabilities/{id}/write-off", """{"note":"x"}"""),
        ("GET", "vehicles/{id}", null),
        ("PUT", "vehicles/{id}", """{"plateNumber":"XX0000XX","price":1}"""),
        ("DELETE", "vehicles/{id}", null),
        ("PATCH", "vehicles/{id}/change-status", """{"vehicleStatusId":"@vehicleStatus"}"""),
        ("GET", "vehicle-assignments/{id}", null),
        ("GET", "vehicle-assignments/user/{userId}", null),
        ("GET", "vehicle-assignments/vehicle/{vehicleId}/active", null),
        ("PATCH", "vehicle-assignments/{id}/return", """{"returnedLocationId":"@ownLocation"}"""),
        ("PATCH", "vehicle-assignments/{id}/due", """{"dueAt":"2099-01-01T00:00:00Z"}"""),
        ("GET", "vehicle-transfers/{id}", null),
        ("PATCH", "vehicle-transfers/{id}/accept", """{"responderUserId":"@ownUser"}"""),
        ("PATCH", "vehicle-transfers/{id}/reject", """{"responderUserId":"@ownUser"}"""),
        ("PATCH", "vehicle-transfers/{id}/cancel", """{"initiatorUserId":"@ownUser"}"""),
        ("GET", "vehicle-couplings/{id}", null),
        ("GET", "vehicle-couplings/vehicle/{vehicleId}/active", null),
        ("PATCH", "vehicle-couplings/{id}/uncouple", null),
        ("GET", "vehicle-maintenance/{id}", null),
        ("GET", "vehicle-maintenance/vehicle/{vehicleId}/usage", null),
        ("PUT", "vehicle-maintenance/{id}", """{"kind":0,"performedAt":"2026-01-01T00:00:00Z","cost":1}"""),
        ("DELETE", "vehicle-maintenance/{id}", null),
        ("GET", "vehicle-documents/{id}", null),
        ("PUT", "vehicle-documents/{id}", """{"vehicleDocumentTypeId":"@documentType","number":"x"}"""),
        ("DELETE", "vehicle-documents/{id}", null),
        ("GET", "vehicle-photos/vehicle/{vehicleId}", null),
        ("GET", "vehicle-photos/vehicle/{vehicleId}/cover", null),
        ("GET", "vehicle-photos/{id}/file", null),
        ("DELETE", "vehicle-photos/{id}", null),
        ("GET", "fuel-logs/{id}", null),
        ("GET", "fuel-logs/{id}/receipt", null),
        ("PATCH", "fuel-logs/{id}/approve", """{"approvedByUserId":"@ownUser"}"""),
        ("PATCH", "fuel-logs/{id}/reject", """{"approvedByUserId":"@ownUser"}""")
    ];

    /// <summary>Створення записів: по черзі кожен ідентифікатор підміняється чужим.</summary>
    private static readonly (string Route, string Body)[] Creations =
    [
        ("locations", """{"name":"@unique","locationTypeId":"@locationType","latitude":1,"longitude":1}"""),
        ("tools", """{"toolTypeId":"@toolType","brandId":"@brand","toolStatusId":"@toolStatus","price":1}"""),
        ("detected-tools", """{"photoSessionId":"@session","toolTypeId":"@toolType","brandId":"@brand","confidence":0.5,"redFlagged":false}"""),
        ("detected-tools/batch", """{"items":[{"photoSessionId":"@session","toolTypeId":"@toolType","brandId":"@brand","confidence":0.5,"redFlagged":false}]}"""),
        ("tool-assignments", """{"takenDetectedToolId":"@detected","toolId":"@tool","userId":"@user","takenLocationId":"@location"}"""),
        ("tool-assignments/batch", """{"items":[{"takenDetectedToolId":"@detected","toolId":"@tool2","userId":"@user","locationId":"@location"}]}"""),
        ("tool-assignments/batch/return", """{"items":[{"toolAssignmentId":"@assignment","locationId":"@location","returnedDetectedToolId":"@detected"}]}"""),
        ("tool-transfers", """{"fromUserId":"@user","toUserId":"@user2","toolId":"@tool"}"""),
        ("tool-valuations/liabilities", """{"toolAssignmentId":"@assignment","lost":true,"compensationAmount":1}"""),
        ("tool-photos", "form:toolId=@tool&photoTypeId=@photoType"),
        ("photos-for-detection", "form:photoSessionId=@session"),
        ("tools/with-assignment", "form:userId=@user&actionTypeId=@actionType&photoTypeId=@photoType&locationId=@location&toolTypeId=@toolType&toolStatusId=@toolStatus&brandId=@brand"),
        ("vehicles", """{"vehicleCategoryId":"@vehicleCategory","vehicleStatusId":"@vehicleStatus","vehicleBrandId":"@vehicleBrand","plateNumber":"@unique"}"""),
        ("vehicle-assignments", """{"vehicleId":"@vehicle","userId":"@user","takenLocationId":"@location"}"""),
        ("vehicle-transfers", """{"vehicleId":"@vehicle","fromUserId":"@user","toUserId":"@user2"}"""),
        ("vehicle-couplings", """{"tractorVehicleId":"@vehicle","trailerVehicleId":"@trailer"}"""),
        ("vehicle-maintenance", """{"vehicleId":"@vehicle","kind":0,"performedAt":"2026-01-01T00:00:00Z","cost":1}"""),
        ("vehicle-documents", """{"vehicleId":"@vehicle","vehicleDocumentTypeId":"@documentType","number":"1"}"""),
        ("vehicle-photos", "form:vehicleId=@vehicle&photoTypeId=@photoType"),
        ("fuel-logs", "form:vehicleId=@vehicle&userId=@user&fuelKind=0&liters=1&amount=1")
    ];

    /// <summary>Маршрути, де чужих ідентифікаторів передати нікуди.</summary>
    private static readonly string[] Unrelated =
    [
        "POST auth/register", "POST auth/login", "POST auth/refresh", "POST auth/revoke",
        "POST auth/profile/photo", "POST users", "POST photo-sessions",
        // Компанію презентація бере з токена; чужу перевіряє ShowcaseTests.
        "POST showcase", "POST showcase/reset",
        // Без входу й без ідентифікатора: компанію визначає токен із листа.
        "POST email-change/confirm",
        // Чужі позначки й докази перевіряє EvidenceTests, чужу перевірку фото — PhotoCheckTests.
        "PATCH photo-checks/{}/decide", "PATCH attention-flags/{}/review", "GET attention-flags/evidence/{}/{}",
        // Переклади спільні, мова й вигляд — власного профілю (LocalizationTests).
        "GET translations/{}", "PUT translations/{}", "DELETE translations/{}", "PUT auth/preferences",
        "PUT auth/company-language",
        // Клички перевіряє NicknameTests (чужий інструмент — 404).
        "PUT tools/{}/nickname",
        // Правки своїх змін і звітів перевіряє WorkEditsTests (чужий запис — 404).
        "PUT edit-policy", "POST work-shifts/manual", "PATCH work-shifts/{}/own", "PATCH work-reports/{}",
        "POST work-reports/{}/photos", "DELETE work-reports/{}/photos/{}", "GET work-reports/{}/edits",
        // Репорти й контури перевіряє DamageReportTests; чужі репорти — нижче там само за компанією.
        "GET damage-reports/{}", "POST damage-reports", "PATCH damage-reports/{}/decide",
        "POST damage-reports/{}/acknowledge", "POST damage-reports/{}/invoice", "GET damage-reports/{}/invoice",
        // Порівняння фото чужого репорту — 404 (PhotoComparisonTests).
        "GET damage-reports/{}/comparisons", "POST damage-reports/{}/comparisons",
        "GET tools/{}/holders", "POST contours", "DELETE contours/{}", "PUT contours/vehicle-categories/{}",
        "PUT contours/tool-types/{}",
        // Доступ розробника та запити перевіряє DeveloperAccessTests (чужий запис — 404 за компанією).
        "DELETE developer-access/{}", "POST developer-access", "POST developer/redeem",
        "POST developer/companies/{}/enter", "GET developer/requests/{}/file", "PATCH developer/requests/{}",
        "POST developer-requests", "GET developer-requests/{}/file",
        // Чужі ідентифікатори в синхронізації та проблеми чужої компанії перевіряє SyncTests.
        "POST sync", "POST sync/review", "POST subscription/pay",
        // Запити входу в панель не належать компанії, поки їх не підтвердить користувач; перевіряє AdminLoginTests.
        "POST import/{}/preview", "POST import/{}/commit", // ізоляцію й права перевіряє ImportTests
        "GET statistics/workers/{}", // перевіряє StatisticsTests: чужий працівник → 404
        // Модуль у адресі — назва, а не запис; компанія береться з токена.
        "PUT modules/{}",
        // Чужі зміни (лише з увімкненим модулем) перевіряє WorkTimeTests.
        "GET work-shifts/{}", "GET work-shifts/{}/edits", "PATCH work-shifts/{}",
        // Чужі фотозвіти перевіряє WorkReportTests.
        "GET work-reports/{}", "GET work-reports/{}/photos/{}", "PATCH work-reports/{}/review",
        "POST work-reports/{}/comments",
        // Чужі оренди перевіряє RentalTests.
        "GET rentals/{}", "POST rentals/{}/items/{}/handover", "POST rentals/{}/items/{}/return",
        "POST rentals/{}/close", "POST rentals/{}/cancel", "POST rentals/{}/payments",
        "GET rentals/{}/items/{}/photos/{}", "POST rentals", "POST renters",
        "POST auth/admin-login/{}/approve", "POST auth/admin-login/{}/deny",
        // Чуже завдання розпізнавання → 404 і ліміти appdeveloper перевіряє DetectionQueueTests.
        "GET detection-jobs/{}", "PATCH detection-jobs/{}/cancel", "PUT system/detection-limit", "GET system/detection-limit/companies/{}",
        "PUT system/detection-limit/companies/{}", "DELETE system/detection-limit/companies/{}",
        "POST auth/admin-login/request", "POST auth/admin-login/complete", "POST auth/admin-login/lookup", "GET sync/problems/{}/file", "PATCH sync/problems/{}/resolve"
    ];

    /// <summary>Довідники: ізоляцію власних записів перевіряє <see cref="DictionaryTests"/>.</summary>
    [GeneratedRegex("^(roles|action-types|photo-types|tool-statuses|vehicle-statuses|brands|models|tool-types|tool-subtypes|location-types|vehicle-brands|vehicle-models|vehicle-categories|vehicle-document-types)(/|$)")]
    private static partial Regex Dictionaries();

    [Fact]
    public async Task Another_company_cannot_read_or_change_anything()
    {
        var (a, aIds) = await DemoCompanyAsync();
        var b = await TestCompany.RegisterAsync(factory);
        var bIds = await OwnIdsAsync(b);
        var foreignRecords = await PrivateIdsAsync(a);

        // Спільні довідники однакові для обох.
        foreach (var kind in new[] { "toolStatus", "photoType", "actionType", "vehicleStatus", "systemLocationType" })
            bIds[kind] = aIds[kind];

        var before = await SnapshotAsync(a);
        var failures = new List<string>();

        // 1. Власні списки Б не містять записів А.
        foreach (var list in Lists)
            CheckClean(failures, $"GET {list}", await b.Client.GetStringAsync(list), foreignRecords, list);
        foreach (var report in new[] { "overdue-report", "fleet-stats", "tools/placements", "fuel-logs/pending",
                     "vehicle-documents/expiring", "tools/search-any", "tool-valuations/liabilities/debts",
                     "tool-valuations/inventory", "vehicles/search?plate=a", "locations/nearest?latitude=50&longitude=30",
                     $"tools/search-available?toolTypeId={aIds["toolType"]}" })
        {
            var response = await b.Client.GetAsync(report);
            CheckClean(failures, $"GET {report}", await response.Content.ReadAsStringAsync(), foreignRecords, report);
        }

        // 2. Чужий ідентифікатор в адресі.
        foreach (var (method, route, body) in ById)
        {
            var url = Resolve(route, aIds);
            var response = await SendAsync(b.Client, method, url,
                body is null ? null : Fill(body, kind => kind.StartsWith("own")
                    ? bIds[char.ToLower(kind[3]) + kind[4..]]
                    : aIds[kind]));
            var text = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode && method == "GET")
                CheckClean(failures, $"{method} {route}", text, foreignRecords, url);
            else if (response.StatusCode is not (HttpStatusCode.NotFound or HttpStatusCode.Forbidden))
                failures.Add($"{method} {route} -> {(int)response.StatusCode}: {text}");
        }

        // 3. Чужий ідентифікатор у тілі запиту на створення.
        foreach (var (route, body) in Creations)
        {
            var kinds = Token().Matches(body).Select(m => m.Groups[1].Value)
                .Where(k => k is not ("unique" or "toolStatus" or "photoType" or "actionType" or "vehicleStatus"))
                .Distinct()
                .ToList();

            foreach (var foreign in kinds)
            {
                var response = await SendAsync(b.Client, "POST", route,
                    Fill(body, kind => kind == foreign ? aIds[kind] : bIds[kind]));
                if (response.IsSuccessStatusCode || (int)response.StatusCode >= 500)
                    failures.Add($"POST {route} з чужим {foreign} -> {(int)response.StatusCode}: " +
                                 await response.Content.ReadAsStringAsync());
            }

            // Той самий запит цілком зі своїми даними доходить далі за валідацію —
            // інакше відмови вище нічого б не доводили.
            var own = await SendAsync(b.Client, "POST", route, Fill(body, kind => bIds[kind]));
            output.WriteLine($"own POST {route} -> {(int)own.StatusCode}");
            if (own.StatusCode == HttpStatusCode.BadRequest || (int)own.StatusCode >= 500)
                failures.Add($"POST {route} зі своїми даними -> {(int)own.StatusCode}: " +
                             await own.Content.ReadAsStringAsync());
        }

        // Автор запису про роботи береться з токена, а не з тіла запиту.
        var maintenance = await SendAsync(b.Client, "POST", "vehicle-maintenance",
            $$"""{"vehicleId":"{{bIds["vehicle"]}}","kind":0,"performedAt":"2026-01-01T00:00:00Z","cost":1,"createdByUserId":"{{aIds["user"]}}"}""");
        CheckClean(failures, "POST vehicle-maintenance",
            await maintenance.Content.ReadAsStringAsync(), foreignRecords, "");

        var after = await SnapshotAsync(a);
        foreach (var list in Lists)
            if (before[list] != after[list])
                failures.Add($"Дані компанії А змінились: {list}");

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    /// <summary>
    /// Власний запис в адресі, а чужий ідентифікатор — у тілі: зовнішній ключ такого не відхиляє.
    /// </summary>
    [Fact]
    public async Task A_foreign_id_in_the_body_of_a_change_is_refused()
    {
        var a = (await TestCompany.RegisterAsync(factory)).Client;
        var b = await TestCompany.RegisterAsync(factory);
        var own = await OwnIdsAsync(b);
        async Task<string> New(string list, string extra = "") =>
            await CreateAsync(a, list, $$"""{"title":"foreign-{{Guid.NewGuid():N}}"{{extra}}}""");
        var (brand, type, vehicleBrand, category) = (await New("brands"), await New("tool-types"),
            await New("vehicle-brands"), await New("vehicle-categories", ""","usageUnit":1"""));
        var model = await New("models", $$""","brandId":"{{brand}}","toolTypeId":"{{type}}" """);
        var vehicleModel = await New("vehicle-models",
            $$""","vehicleBrandId":"{{vehicleBrand}}","vehicleCategoryId":"{{category}}" """);
        var place = $"\"name\":\"b-{Guid.NewGuid():N}\",\"latitude\":1,\"longitude\":1";
        var status = own["toolStatus"];

        (string Method, string Url, string Body)[] calls =
        [
            ("PUT", $"locations/{own["location"]}", $$"""{ {{place}},"locationTypeId":"{{await New("location-types")}}"}"""),
            ("PUT", $"tools/{own["tool2"]}", $$"""{"toolTypeId":"{{type}}"}"""),
            ("PUT", $"tools/{own["tool2"]}", $$"""{"brandId":"{{brand}}"}"""),
            ("PUT", $"tools/{own["tool2"]}", $$"""{"modelId":"{{model}}"}"""),
            ("POST", "tools", $$"""{"toolTypeId":"{{own["toolType"]}}","modelId":"{{model}}","toolStatusId":"{{status}}","price":1}"""),
            ("PUT", $"vehicles/{own["vehicle"]}", $$"""{"vehicleCategoryId":"{{category}}"}"""),
            ("PUT", $"vehicles/{own["vehicle"]}", $$"""{"vehicleBrandId":"{{vehicleBrand}}"}"""),
            ("PUT", $"vehicles/{own["vehicle"]}", $$"""{"vehicleModelId":"{{vehicleModel}}"}"""),
            ("POST", "vehicles", $$"""{"vehicleCategoryId":"{{own["vehicleCategory"]}}","vehicleModelId":"{{vehicleModel}}","vehicleStatusId":"{{own["vehicleStatus"]}}","plateNumber":"Z1"}""")
        ];
        var failures = new List<string>();
        foreach (var (method, url, body) in calls)
        {
            var response = await SendAsync(b.Client, method, url, body);
            if ((int)response.StatusCode is < 400 or >= 500)
                failures.Add($"{method} {url} {body} -> {(int)response.StatusCode}");
        }

        // Контроль: ті самі записи зі своїми значеннями змінюються.
        await (await SendAsync(b.Client, "PUT", $"tools/{own["tool2"]}", $$"""{"brandId":"{{own["brand"]}}"}"""))
            .ReadAsync<JsonElement>();
        await (await SendAsync(b.Client, "PUT", $"locations/{own["location"]}",
            $$"""{ {{place}},"locationTypeId":"{{own["locationType"]}}"}""")).ReadAsync<JsonElement>();
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void Every_route_taking_an_id_is_covered()
    {
        static string Normalize(string method, string route) =>
            $"{method} {Regex.Replace(route.Split('?')[0].Trim('/'), @"\{[^}]*\}", "{}")}";

        var covered = ById.Select(c => Normalize(c.Method, c.Route))
            .Concat(Creations.Select(c => Normalize("POST", c.Route)))
            .Concat(Unrelated)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = factory.Services.GetServices<EndpointDataSource>()
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .SelectMany(endpoint => endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods
                .Select(method => (method, route: endpoint.RoutePattern.RawText!.Trim('/'))) ?? [])
            .Where(e => e.method != "GET" || e.route.Contains('{'))
            .Where(e => !Dictionaries().IsMatch(e.route) && e.route != "auth/profile/photo")
            .Select(e => Normalize(e.method, e.route))
            .Where(key => !covered.Contains(key))
            .Order()
            .ToList();

        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
    }

    // ---- дані обох компаній ------------------------------------------------

    private async Task<(HttpClient Client, Dictionary<string, string> Ids)> DemoCompanyAsync()
    {
        // Компанія з прикладами в кожній таблиці — презентація.
        var company = await TestCompany.RegisterAsync(factory);
        var a = await ShowcaseTests.EnterAsync(company);

        var ids = await SharedIdsAsync(a);
        foreach (var list in Lists)
        {
            var items = await ItemsAsync(a, list);
            if (items.Count > 0) ids[list] = items[0].GetProperty("id").GetString()!;
        }

        var assignments = await ItemsAsync(a, "tool-assignments");
        var active = assignments.First(x => x.GetProperty("returnedAt").ValueKind == JsonValueKind.Null);
        ids["assignment"] = active.GetProperty("id").GetString()!;
        ids["tool"] = active.GetProperty("toolId").GetString()!;
        ids["tool2"] = ids["tool"];
        ids["user"] = active.GetProperty("userId").GetString()!;
        ids["user2"] = ids["user"];
        ids["location"] = ids["locations"];

        var vehicles = await ItemsAsync(a, "vehicles");
        ids["vehicle"] = vehicles[0].GetProperty("id").GetString()!;
        ids["trailer"] = vehicles[1].GetProperty("id").GetString()!;

        // Сесії розпізнавання демо-набір може не мати — додаємо свої.
        ids["session"] = await CreateAsync(a, "photo-sessions",
            $$"""{"latitude":50,"longitude":30,"actionTypeId":"{{ids["actionType"]}}"}""");
        ids["detected"] = await CreateAsync(a, "detected-tools",
            $$"""{"photoSessionId":"{{ids["session"]}}","toolTypeId":"{{ids["toolType"]}}","confidence":0.9,"redFlagged":false}""");
        ids["photos-for-detection"] = await CreateAsync(a, "photos-for-detection",
            Fill("form:photoSessionId=@session", kind => ids[kind]));
        ids["brand"] = await CreateOrFindAsync(a, "brands", "isolation-a-brand");
        ids["locationType"] = await CreateOrFindAsync(a, "location-types", "isolation-a-type");
        ids["toolType"] = await CreateOrFindAsync(a, "tool-types", "isolation-a-tooltype");
        ids["vehicleBrand"] = await CreateOrFindAsync(a, "vehicle-brands", "isolation-a-vbrand");
        ids["vehicleCategory"] = await CreateOrFindAsync(a, "vehicle-categories", "isolation-a-category",
            ""","usageUnit":1 """);
        ids["documentType"] = await CreateOrFindAsync(a, "vehicle-document-types", "isolation-a-doctype");

        return (a, ids);
    }

    private static async Task<Dictionary<string, string>> SharedIdsAsync(HttpClient client)
    {
        async Task<string> First(string list, string title) =>
            (await ItemsAsync(client, list)).Single(x => x.GetProperty("title").GetString() == title)
            .GetProperty("id").GetString()!;

        return new Dictionary<string, string>
        {
            ["toolType"] = await First("tool-types", "дриль"),
            ["toolStatus"] = await First("tool-statuses", "доступний"),
            ["photoType"] = await First("photo-types", "front"),
            ["actionType"] = await First("action-types", "take"),
            ["systemLocationType"] = await First("location-types", "склад"),
            ["vehicleStatus"] = await First("vehicle-statuses", "простій"),
            ["vehicleCategory"] = await First("vehicle-categories", "бус"),
            ["documentType"] = await First("vehicle-document-types", "каско")
        };
    }

    private static async Task<Dictionary<string, string>> OwnIdsAsync(TestCompany company)
    {
        var client = company.Client;
        var ids = await SharedIdsAsync(client);
        ids["user"] = company.Owner.Id.ToString();
        ids["user2"] = (await company.AddUserAsync("worker")).User.Id.ToString();
        ids["brand"] = await CreateOrFindAsync(client, "brands", $"b-{Guid.NewGuid():N}");
        ids["locationType"] = ids["systemLocationType"];
        ids["vehicleBrand"] = await CreateOrFindAsync(client, "vehicle-brands", $"b-{Guid.NewGuid():N}");
        ids["location"] = await CreateAsync(client, "locations",
            $$"""{"name":"b-{{Guid.NewGuid():N}}","locationTypeId":"{{ids["systemLocationType"]}}","latitude":1,"longitude":1}""");
        var tool = $$"""{"toolTypeId":"{{ids["toolType"]}}","toolStatusId":"{{ids["toolStatus"]}}","price":10}""";
        ids["tool"] = await CreateAsync(client, "tools", tool);
        ids["tool2"] = await CreateAsync(client, "tools", tool);
        ids["session"] = await CreateAsync(client, "photo-sessions",
            $$"""{"latitude":1,"longitude":1,"actionTypeId":"{{ids["actionType"]}}"}""");
        ids["detected"] = await CreateAsync(client, "detected-tools",
            $$"""{"photoSessionId":"{{ids["session"]}}","toolTypeId":"{{ids["toolType"]}}","confidence":0.9,"redFlagged":false}""");
        ids["assignment"] = await CreateAsync(client, "tool-assignments",
            $$"""{"takenDetectedToolId":"{{ids["detected"]}}","toolId":"{{ids["tool"]}}","userId":"{{ids["user"]}}","takenLocationId":"{{ids["location"]}}"}""");
        var vehicle = (string plate) =>
            $$"""{"vehicleCategoryId":"{{ids["vehicleCategory"]}}","vehicleStatusId":"{{ids["vehicleStatus"]}}","plateNumber":"{{plate}}"}""";
        ids["vehicle"] = await CreateAsync(client, "vehicles", vehicle($"B{Guid.NewGuid():N}"[..8]));
        ids["trailer"] = await CreateAsync(client, "vehicles", vehicle($"T{Guid.NewGuid():N}"[..8]));
        return ids;
    }

    private static async Task<List<JsonElement>> ItemsAsync(HttpClient client, string list)
    {
        var json = await (await client.GetAsync(list)).ReadAsync<JsonElement>();
        return json.EnumerateArray().ToList();
    }

    private static async Task<HashSet<string>> PrivateIdsAsync(HttpClient client)
    {
        var ids = new HashSet<string>();
        foreach (var list in Lists)
            foreach (var item in await ItemsAsync(client, list))
                ids.Add(item.GetProperty("id").GetString()!);
        return ids;
    }

    private static async Task<Dictionary<string, string>> SnapshotAsync(HttpClient client)
    {
        var snapshot = new Dictionary<string, string>();
        foreach (var list in Lists)
            snapshot[list] = string.Join('\n',
                (await ItemsAsync(client, list)).Select(x => x.GetRawText()).Order(StringComparer.Ordinal));
        return snapshot;
    }

    private static async Task<string> CreateAsync(HttpClient client, string route, string body)
    {
        var response = await SendAsync(client, "POST", route, body);
        var json = await response.ReadAsync<JsonElement>();
        return json.GetProperty("id").GetString()!;
    }

    private static async Task<string> CreateOrFindAsync(HttpClient client, string list, string title, string extra = "")
    {
        var existing = (await ItemsAsync(client, list))
            .FirstOrDefault(x => x.GetProperty("title").GetString() == title);
        return existing.ValueKind == JsonValueKind.Object
            ? existing.GetProperty("id").GetString()!
            : await CreateAsync(client, list, $$"""{"title":"{{title}}"{{extra}}}""");
    }

    // ---- запити -------------------------------------------------------------

    [GeneratedRegex("@([A-Za-z0-9]+)")]
    private static partial Regex Token();

    private static string Fill(string template, Func<string, string> value) =>
        Token().Replace(template, m => m.Groups[1].Value switch
        {
            "unique" => Guid.NewGuid().ToString("N")[..12],
            "itest" => "@itest",
            var kind => value(kind)
        });

    /// <summary>Значення параметрів адреси: {id} залежить від першої частини маршруту.</summary>
    private static string Resolve(string route, Dictionary<string, string> ids)
    {
        var segments = route.Split('/');
        var list = segments[0] == "tool-valuations" ? "tool-valuations/liabilities" : segments[0];
        var url = route
            .Replace("{userId}", ids["user"])
            .Replace("{toolId}", ids["tool"])
            .Replace("{sessionId}", ids["session"])
            .Replace("{vehicleId}", ids["vehicle"]);

        if (url.Contains("{id}"))
            url = url.Replace("{id}", list == "tool-assignments" ? ids["assignment"] : ids[list]);

        return Fill(url, kind => ids[kind]);
    }

    /// <summary>Необроблений виняток сервера — теж відповідь 500, а не обрив тесту.</summary>
    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string url, string? body)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (body is not null && body.StartsWith("form:"))
        {
            var form = new MultipartFormDataContent();
            foreach (var pair in body["form:".Length..].Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = pair.Split('=', 2);
                form.Add(new StringContent(parts[1]), parts[0]);
            }

            var file = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xD9]);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            form.Add(file, "file", "photo.jpg");
            request.Content = form;
        }
        else if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        try
        {
            return await client.SendAsync(request);
        }
        catch (Exception ex)
        {
            return new HttpResponseMessage(HttpStatusCode.InternalServerError)
            {
                RequestMessage = request,
                Content = new StringContent(ex.Message)
            };
        }
    }

    private static void CheckClean(
        List<string> failures, string call, string body, HashSet<string> foreignIds, string url)
    {
        var leaked = foreignIds.Where(id => body.Contains(id) && !url.Contains(id)).Take(3).ToList();
        if (leaked.Count > 0)
            failures.Add($"{call} показує дані компанії А: {string.Join(", ", leaked)}");
    }
}
