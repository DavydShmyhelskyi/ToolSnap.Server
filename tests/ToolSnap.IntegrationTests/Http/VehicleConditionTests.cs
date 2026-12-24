using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.DTOs;
using Application.Entities.Sync;
using Domain.Models.Evidence;
using Domain.Models.Notifications;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>
/// Списану техніку не бере ніхто; у ремонті чи на ТО її беруть, а адміністрація про це дізнається. Пошкодження,
/// помічене при отриманні, — репорт, а не борг.
/// </summary>
[Collection(ApiCollection.Name)]
public class VehicleConditionTests(ApiFactory factory)
{
    private const string Pixel =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    private static readonly SyncFileDto[] Sides =
        [.. new[] { "front", "back", "left", "right", "dashboard" }.Select(Photo)];

    private sealed record Site(TestCompany Company, UserDto Worker, HttpClient Phone, Guid Location, Guid Vehicle);

    private static SyncFileDto Photo(string kind) => new(kind, "p.png", "image/png", Pixel);

    private static async Task<Guid> IdOfAsync(HttpClient client, string list, string title)
        => (await (await client.GetAsync(list)).ReadAsync<List<JsonElement>>())
            .Single(x => x.GetProperty("title").GetString() == title).GetProperty("id").GetGuid();

    private static async Task<Guid> CreatedIdAsync<TBody>(HttpClient client, string route, TBody body)
        => (await (await client.PostAsJsonAsync(route, body)).ReadAsync<JsonElement>()).GetProperty("id").GetGuid();

    private static async Task<SyncResponseDto> SyncAsync(HttpClient client, params SyncActionDto[] actions) =>
        await (await client.PostAsJsonAsync("sync", new SyncRequestDto(null, actions))).ReadAsync<SyncResponseDto>();

    private static async Task<SyncActionResult> DoAsync(HttpClient client, string type, SyncActionData data,
        params SyncFileDto[] files) =>
        (await SyncAsync(client, new SyncActionDto(Guid.NewGuid(), type, DateTime.UtcNow, null, data, files)))
        .Results.Single();

    private async Task<Site> SiteAsync(string status)
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (user, phone) = await company.AddUserAsync("worker");
        var client = company.Client;
        var location = await CreatedIdAsync(client, "locations", new CreateLocationDto(
            "Склад", await IdOfAsync(client, "location-types", "склад"), null, 50, 30));
        var vehicle = await CreatedIdAsync(client, "vehicles", new CreateVehicleDto(
            await IdOfAsync(client, "vehicle-categories", "бетонозмішувач"),
            await IdOfAsync(client, "vehicle-statuses", status), null, null,
            $"BM{Random.Shared.Next(1000, 9999)}XX", null, 2020, 100m));
        return new Site(company, user, phone, location, vehicle);
    }

    private static Task<SyncActionResult> TakeAsync(Site site) => DoAsync(site.Phone, SyncActionTypes.VehicleTake,
        new SyncActionData { VehicleId = site.Vehicle, LocationId = site.Location, Usage = 10, Latitude = 50, Longitude = 30 },
        Sides);

    private static async Task SetStatusAsync(Site site, string status) =>
        (await site.Company.Client.PatchAsJsonAsync($"vehicles/{site.Vehicle}/change-status",
            new ChangeVehicleStatusDto(await IdOfAsync(site.Company.Client, "vehicle-statuses", status))))
        .EnsureSuccessStatusCode();

    private static async Task<List<AttentionFlagDto>> FlagsAsync(Site site) =>
        await (await site.Company.Client.GetAsync("attention-flags?open=true")).ReadAsync<List<AttentionFlagDto>>();

    private async Task<List<NotificationOutboxItem>> QueuedAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var id = new Domain.Models.Users.UserId(userId);
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().NotificationOutbox
            .AsNoTracking().Where(x => x.UserId == id && x.Kind == OutboxKinds.VehicleCondition).ToListAsync();
    }

    private static async Task<string?> MarkAsync(Site site) =>
        (await SyncAsync(site.Phone)).Changed.Vehicles.Single(v => v.Id == site.Vehicle).Mark;

    [Fact]
    public async Task A_written_off_vehicle_is_taken_by_nobody()
    {
        var site = await SiteAsync("списана");

        var byWorker = await TakeAsync(site);
        var byAdmin = await site.Company.Client.PostAsJsonAsync("vehicle-assignments",
            new CreateVehicleAssignmentDto(site.Vehicle, site.Worker.Id, site.Location, null));

        Assert.Equal(("rejected", "vehicle_written_off"), (byWorker.Status, byWorker.Code));
        Assert.Contains("списано", byWorker.Error);
        Assert.Equal(HttpStatusCode.Conflict, byAdmin.StatusCode);
        Assert.Equal("written_off", await MarkAsync(site));
        // Панель попереджає ще до закріплення: позначка є і в пошуку за номером.
        var found = await (await site.Company.Client.GetAsync("vehicles/search?plate=BM"))
            .ReadAsync<List<VehicleSearchResultDto>>();
        Assert.Equal("written_off", found.Single(v => v.Id == site.Vehicle).Mark);
    }

    [Fact]
    public async Task A_vehicle_written_off_while_held_is_returned_but_not_passed_on()
    {
        var site = await SiteAsync("в роботі");
        var (receiver, receiverPhone) = await site.Company.AddUserAsync("worker");
        Assert.Equal("applied", (await TakeAsync(site)).Status);
        Assert.Equal("applied", (await DoAsync(site.Phone, SyncActionTypes.VehicleTransfer,
            new SyncActionData { VehicleId = site.Vehicle, ToUserId = receiver.Id })).Status);
        var transfer = (await SyncAsync(receiverPhone)).Changed.VehicleTransfers.Single().Id;
        await SetStatusAsync(site, "списана");

        var accept = await DoAsync(receiverPhone, SyncActionTypes.VehicleTransferAccept,
            new SyncActionData { TransferId = transfer, Usage = 11 }, Sides);
        await DoAsync(receiverPhone, SyncActionTypes.VehicleTransferReject, new SyncActionData { TransferId = transfer });
        var again = await DoAsync(site.Phone, SyncActionTypes.VehicleTransfer,
            new SyncActionData { VehicleId = site.Vehicle, ToUserId = receiver.Id });
        var returned = await DoAsync(site.Phone, SyncActionTypes.VehicleReturn,
            new SyncActionData { VehicleId = site.Vehicle, LocationId = site.Location, Usage = 12 }, Sides);

        Assert.Equal(("rejected", "vehicle_written_off"), (accept.Status, accept.Code));
        Assert.Equal(("rejected", "vehicle_written_off"), (again.Status, again.Code));
        Assert.Equal("applied", returned.Status);
    }

    [Theory]
    [InlineData("в ремонті", "repair", AttentionCodes.VehicleInRepair, "Узяли техніку, яка в ремонті")]
    [InlineData("на то", "service", AttentionCodes.VehicleInService, "Узяли техніку, яка на ТО")]
    public async Task A_vehicle_out_of_service_is_taken_and_the_administration_is_told_why(
        string status, string mark, string code, string title)
    {
        var site = await SiteAsync("в роботі");
        // Причина — з невирішеного репорту: її ж бачить працівник у попередженні.
        (await site.Company.Client.PostAsJsonAsync("damage-reports", new
        {
            vehicleId = site.Vehicle,
            stage = "card",
            severity = "partial",
            description = "Підтікає гальмівна рідина"
        })).EnsureSuccessStatusCode();
        await SetStatusAsync(site, status);
        Assert.Equal(mark, await MarkAsync(site));

        var taken = await TakeAsync(site);

        Assert.Equal("applied", taken.Status);
        var flag = Assert.Single(await FlagsAsync(site), f => f.Code == code);
        Assert.Equal(("orange", "take", "Підтікає гальмівна рідина"), (flag.Severity, flag.Action, flag.Details));
        var push = Assert.Single(await QueuedAsync(site.Company.Owner.Id));
        Assert.Equal(title, push.Title);
        Assert.Contains("Підтікає гальмівна рідина", push.Body);
        Assert.Contains(site.Worker.FullName, push.Body);
        Assert.Empty(await QueuedAsync(site.Worker.Id));
    }

    [Fact]
    public async Task A_working_vehicle_bothers_nobody()
    {
        var site = await SiteAsync("в роботі");

        Assert.Equal("applied", (await TakeAsync(site)).Status);

        Assert.Null(await MarkAsync(site));
        Assert.Empty(await QueuedAsync(site.Company.Owner.Id));
        Assert.DoesNotContain(await FlagsAsync(site),
            f => f.Code is AttentionCodes.VehicleInRepair or AttentionCodes.VehicleInService);
    }

    /// <summary>Чотири способи отримати: узяти чи прийняти інструмент або техніку.</summary>
    [Theory]
    [InlineData("take", false)]
    [InlineData("accept", false)]
    [InlineData("take", true)]
    [InlineData("accept", true)]
    public async Task Damage_noticed_on_receipt_is_a_report_and_nobodys_debt(string stage, bool vehicle)
    {
        var site = await SiteAsync("в роботі");
        var client = site.Company.Client;
        var (receiver, receiverPhone) = await site.Company.AddUserAsync("worker");
        var tool = await CreatedIdAsync(client, "tools", new CreateToolDto(
            await IdOfAsync(client, "tool-types", "дриль"), null, null,
            await IdOfAsync(client, "tool-statuses", "доступний"), $"sn-{Guid.NewGuid():N}"[..12], 1500m));
        var item = vehicle ? new SyncActionData { VehicleId = site.Vehicle } : new SyncActionData { ToolId = tool };
        var previous = vehicle
            ? await TakeAsync(site)
            : await DoAsync(site.Phone, SyncActionTypes.ToolTake, item with { LocationId = site.Location }, Photo("photo"));
        Assert.Equal("applied", previous.Status);
        var next = stage == "take"
            ? await DoAsync(site.Phone, vehicle ? SyncActionTypes.VehicleReturn : SyncActionTypes.ToolReturn,
                item with { LocationId = site.Location, Usage = 11 }, vehicle ? Sides : [Photo("photo")])
            : await DoAsync(site.Phone, vehicle ? SyncActionTypes.VehicleTransfer : SyncActionTypes.ToolTransfer,
                item with { ToUserId = receiver.Id });
        Assert.Equal("applied", next.Status);

        var noPhoto = await DoAsync(receiverPhone, SyncActionTypes.DamageReport, item with
        { Stage = stage, Severity = "partial", Description = "тріснув корпус" });
        var sent = await DoAsync(receiverPhone, SyncActionTypes.DamageReport, item with
        { Stage = stage, Severity = "partial", Description = "тріснув корпус" }, Photo("photo"));

        Assert.Equal("rejected", noPhoto.Status);
        Assert.Equal("applied", sent.Status);
        var report = Assert.Single(await (await client.GetAsync("damage-reports")).ReadAsync<List<DamageReportDto>>());
        // Відповідає попередній, а не той, хто помітив; суму й платника вирішить адміністратор.
        Assert.Equal((stage, "new", site.Worker.Id), (report.Stage, report.Status, report.ResponsibleUserId!.Value));
        Assert.Null(report.Amount);
        Assert.Null(report.Payer);
        using var scope = factory.Services.CreateScope();
        var company = new Domain.Models.Users.UserId(site.Worker.Id);
        var other = new Domain.Models.Users.UserId(receiver.Id);
        var liabilities = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().ToolLiabilities
            .IgnoreQueryFilters().AsNoTracking().Where(l => l.UserId == company || l.UserId == other).ToListAsync();
        Assert.DoesNotContain(liabilities, l => l.IsDebt || l.CompensationAmount is not null);
    }
}
