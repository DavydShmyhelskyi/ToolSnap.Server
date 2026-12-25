using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.DTOs;
using Application.Common.Interfaces.Services;
using Application.Entities.Sync;
using Domain.Models.ToolLiabilities;
using Domain.Models.Modules;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Репорти про пошкодження інструмента й техніки, борги та контури.</summary>
[Collection(ApiCollection.Name)]
public class DamageReportTests(ApiFactory factory)
{
    private const string Pixel =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    private sealed record Site(TestCompany Company, UserDto Worker, HttpClient WorkerClient, Guid Location);

    private static async Task<Guid> IdOfAsync(HttpClient client, string list, string title)
        => (await (await client.GetAsync(list)).ReadAsync<List<JsonElement>>())
            .Single(x => x.GetProperty("title").GetString() == title)
            .GetProperty("id").GetGuid();

    private static async Task<Guid> CreatedIdAsync<TBody>(HttpClient client, string route, TBody body)
        => (await (await client.PostAsJsonAsync(route, body)).ReadAsync<JsonElement>()).GetProperty("id").GetGuid();

    private async Task<Site> SiteAsync()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (user, worker) = await company.AddUserAsync("worker");
        var location = await CreatedIdAsync(company.Client, "locations", new CreateLocationDto(
            $"loc-{Guid.NewGuid():N}", await IdOfAsync(company.Client, "location-types", "склад"), null, 50, 30));
        return new Site(company, user, worker, location);
    }

    private static async Task<Guid> ToolAsync(Site site) =>
        await CreatedIdAsync(site.Company.Client, "tools", new CreateToolDto(
            await IdOfAsync(site.Company.Client, "tool-types", "дриль"), null, null,
            await IdOfAsync(site.Company.Client, "tool-statuses", "доступний"), $"sn-{Guid.NewGuid():N}"[..12], 1500m));

    private static SyncFileDto Photo(string kind = "photo") => new(kind, "p.png", "image/png", Pixel);

    private static async Task<SyncResponseDto> SyncAsync(HttpClient client, params SyncActionDto[] actions) =>
        await (await client.PostAsJsonAsync("sync", new SyncRequestDto(null, actions))).ReadAsync<SyncResponseDto>();

    private static SyncActionDto Action(string type, SyncActionData data, params SyncFileDto[] files) =>
        new(Guid.NewGuid(), type, DateTime.UtcNow, null, data, files);

    private static SyncActionDto Take(Site site, Guid tool) => Action(SyncActionTypes.ToolTake,
        new SyncActionData { ToolId = tool, LocationId = site.Location, Latitude = 50, Longitude = 30 }, Photo());

    private static SyncActionDto Report(Guid tool, string stage, params SyncFileDto[] files) =>
        Action(SyncActionTypes.DamageReport, new SyncActionData
        {
            ToolId = tool,
            Stage = stage,
            Severity = "partial",
            Description = "тріснув корпус"
        }, files);

    private static async Task<List<DamageReportDto>> ReportsAsync(HttpClient client) =>
        await (await client.GetAsync("damage-reports")).ReadAsync<List<DamageReportDto>>();

    private async Task<List<ToolLiability>> LiabilitiesAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = new Domain.Models.Users.UserId(userId);
        return await context.ToolLiabilities.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.UserId == id).ToListAsync();
    }

    private static Task<HttpResponseMessage> DecideAsync(Site site, Guid report, DamageDecision decision) =>
        site.Company.Client.PatchAsJsonAsync($"damage-reports/{report}/decide", decision);

    [Fact]
    public async Task A_report_needs_a_photo_and_does_not_make_a_debt_by_itself()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool));

        var bare = await SyncAsync(site.WorkerClient, Report(tool, "card"));
        var done = await SyncAsync(site.WorkerClient, Report(tool, "card", Photo(), Photo()));
        var again = await SyncAsync(site.WorkerClient, Report(tool, "card", Photo()));

        Assert.Equal("rejected", bare.Results[0].Status);
        Assert.Equal("applied", done.Results[0].Status);
        // На одну видачу можна кілька репортів.
        Assert.Equal("applied", again.Results[0].Status);
        var reports = await ReportsAsync(site.Company.Client);
        Assert.Equal(2, reports.Count);
        Assert.All(reports, r => Assert.Equal(site.Worker.Id, r.ResponsibleUserId));
        var liability = Assert.Single(await LiabilitiesAsync(site.Worker.Id));
        Assert.Equal(ToolLiabilityStatus.DamageReported, liability.Status);
        Assert.Null(liability.CompensationAmount);
        // Інструмент не блокується.
        var returned = await SyncAsync(site.WorkerClient, Action(SyncActionTypes.ToolReturn,
            new SyncActionData { ToolId = tool, LocationId = site.Location }, Photo()));
        Assert.Equal("applied", returned.Results[0].Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_phone_with_a_late_clock_does_not_shift_the_blame_to_the_earlier_holder(bool vehicle)
    {
        var site = await SiteAsync();
        var (second, secondClient) = await site.Company.AddUserAsync("worker");
        var (_, thirdClient) = await site.Company.AddUserAsync("worker");
        var item = vehicle ? (await VehicleAsync(site)).Vehicle : await ToolAsync(site);
        SyncActionDto Do(string tool, string car, double hours) => Action(vehicle ? car : tool,
                new SyncActionData
                {
                    ToolId = vehicle ? null : item,
                    VehicleId = vehicle ? item : null,
                    LocationId = site.Location,
                    Latitude = 50,
                    Longitude = 30,
                    Usage = vehicle ? 100 : null
                },
                vehicle ? [Photo("front"), Photo("back"), Photo("left"), Photo("right"), Photo("dashboard")] : [Photo()])
            with
        { OccurredAt = DateTime.UtcNow.AddHours(hours) };
        SyncActionDto TakeAt(double hours) => Do(SyncActionTypes.ToolTake, SyncActionTypes.VehicleTake, hours);
        SyncActionDto ReturnAt(double hours) => Do(SyncActionTypes.ToolReturn, SyncActionTypes.VehicleReturn, hours);

        var first = await SyncAsync(site.WorkerClient, TakeAt(-2), ReturnAt(-1));
        // Другий брав після першого, але його телефон відстає на добу.
        var late = await SyncAsync(secondClient, TakeAt(-26), ReturnAt(-25));
        var report = await SyncAsync(thirdClient, Action(SyncActionTypes.DamageReport, new SyncActionData
        {
            ToolId = vehicle ? null : item,
            VehicleId = vehicle ? item : null,
            Stage = "take",
            Severity = "partial",
            Description = "тріснув корпус"
        }, Photo()));

        Assert.All(first.Results.Concat(late.Results).Concat(report.Results), r => Assert.Equal("applied", r.Status));
        Assert.Equal(second.Id, Assert.Single(await ReportsAsync(site.Company.Client)).ResponsibleUserId);
    }

    [Fact]
    public async Task The_worker_cannot_replace_the_evidence_after_the_decision()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Report(tool, "card", Photo()));
        var report = Assert.Single(await ReportsAsync(site.Company.Client));
        async Task<HttpStatusCode> InvoiceAsync(HttpClient client)
        {
            var file = new ByteArrayContent(Convert.FromBase64String(Pixel));
            file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
            return (await client.PostAsync($"damage-reports/{report.Id}/invoice",
                new MultipartFormDataContent { { file, "File", "i.png" } })).StatusCode;
        }

        Assert.Equal(HttpStatusCode.NoContent, await InvoiceAsync(site.WorkerClient));
        Assert.Equal(HttpStatusCode.NoContent, await InvoiceAsync(site.WorkerClient));
        (await DecideAsync(site, report.Id, new DamageDecision { Status = "closed", Payer = "worker", Amount = 500m })).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Conflict, await InvoiceAsync(site.WorkerClient));
        Assert.Equal(HttpStatusCode.NoContent, await InvoiceAsync(site.Company.Client));
    }

    [Fact]
    public async Task A_transfer_does_not_close_an_undecided_report_and_the_debt_stays_with_the_previous_holder()
    {
        var site = await SiteAsync();
        var (receiver, receiverClient) = await site.Company.AddUserAsync("worker");
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Report(tool, "card", Photo()));
        await SyncAsync(site.WorkerClient, Action(SyncActionTypes.ToolTransfer,
            new SyncActionData { ToolId = tool, ToUserId = receiver.Id }));
        var pending = (await SyncAsync(receiverClient)).Changed.Transfers.Single(t => t.Status == "Pending");

        var accepted = await SyncAsync(receiverClient, Action(SyncActionTypes.TransferAccept,
            new SyncActionData { TransferId = pending.Id }, Photo()));
        var atAccept = await SyncAsync(receiverClient, Report(tool, "accept", Photo()));

        Assert.Equal("applied", accepted.Results[0].Status);
        Assert.Equal("applied", atAccept.Results[0].Status);
        var reports = await ReportsAsync(site.Company.Client);
        Assert.All(reports, r => Assert.Equal(site.Worker.Id, r.ResponsibleUserId));
        Assert.Equal(ToolLiabilityStatus.DamageReported,
            Assert.Single(await LiabilitiesAsync(site.Worker.Id)).Status);
        Assert.Equal(ToolLiabilityStatus.Open, Assert.Single(await LiabilitiesAsync(receiver.Id)).Status);
    }

    [Fact]
    public async Task A_report_sent_while_accepting_blames_the_previous_holder_before_the_transfer_is_done()
    {
        var site = await SiteAsync();
        var (receiver, receiverClient) = await site.Company.AddUserAsync("worker");
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool));
        await SyncAsync(site.WorkerClient, Action(SyncActionTypes.ToolTransfer,
            new SyncActionData { ToolId = tool, ToUserId = receiver.Id }));
        var pending = (await SyncAsync(receiverClient)).Changed.Transfers.Single(t => t.Status == "Pending");

        // Так робить телефон: репорт подається з вікна прийняття, саме прийняття — після нього.
        var report = await SyncAsync(receiverClient, Report(tool, "accept", Photo()));
        var accepted = await SyncAsync(receiverClient, Action(SyncActionTypes.TransferAccept,
            new SyncActionData { TransferId = pending.Id }, Photo()));

        Assert.Equal("applied", report.Results[0].Status);
        Assert.Equal("applied", accepted.Results[0].Status);
        Assert.Equal(site.Worker.Id, Assert.Single(await ReportsAsync(site.Company.Client)).ResponsibleUserId);
        Assert.Equal(ToolLiabilityStatus.DamageReported,
            Assert.Single(await LiabilitiesAsync(site.Worker.Id)).Status);
    }

    [Fact]
    public async Task Closing_without_a_payer_frees_the_worker()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Report(tool, "card", Photo()));
        var id = Assert.Single(await ReportsAsync(site.Company.Client)).Id;

        var closed = await (await DecideAsync(site, id, new DamageDecision { Status = "closed" })).ReadAsync<DamageReportDto>();

        Assert.Equal("company", closed.Payer);
        Assert.Equal(ToolLiabilityStatus.Open, Assert.Single(await LiabilitiesAsync(site.Worker.Id)).Status);
    }

    [Fact]
    public async Task Two_clicks_on_a_decision_make_one_debt()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Report(tool, "card", Photo()));
        var id = Assert.Single(await ReportsAsync(site.Company.Client)).Id;
        var decision = new DamageDecision { Status = "closed", Payer = "worker", Amount = 500 };

        await Task.WhenAll(DecideAsync(site, id, decision), DecideAsync(site, id, decision));

        Assert.Equal(500, (await LiabilitiesAsync(site.Worker.Id)).Sum(l => l.CompensationAmount));
    }

    [Fact]
    public async Task An_unknown_maintenance_record_is_not_attached()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Report(tool, "card", Photo()));
        var id = Assert.Single(await ReportsAsync(site.Company.Client)).Id;

        var response = await DecideAsync(site, id, new DamageDecision { Status = "repair", MaintenanceId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task While_in_repair_a_coworker_sees_the_warning_but_not_the_debt()
    {
        var site = await SiteAsync();
        var (_, coworker) = await site.Company.AddUserAsync("worker");
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Report(tool, "card", Photo()));
        var id = Assert.Single(await ReportsAsync(site.Company.Client)).Id;
        await (await DecideAsync(site, id, new DamageDecision
        { Status = "repair", Payer = "worker", Amount = 700, RepairCost = 900, Note = "впустив" }))
            .ReadAsync<DamageReportDto>();

        async Task<DamageReportDto[]> SeenBy(HttpClient client) =>
        [
            (await (await client.GetAsync("damage-reports/open")).ReadAsync<List<DamageReportDto>>()).Single(r => r.Id == id),
            (await SyncAsync(client)).Changed.DamageReports.Single(r => r.Id == id)
        ];

        Assert.All(await SeenBy(coworker), r =>
        {
            Assert.Equal("тріснув корпус", r.Description);
            Assert.True(r is { Amount: null, Payer: null, RepairCost: null, DecisionNote: null });
        });
        foreach (var client in new[] { site.WorkerClient, site.Company.Client })
            Assert.All(await SeenBy(client), r => Assert.Equal(700, r.Amount));
    }

    [Fact]
    public async Task The_administrator_decides_who_pays_and_the_amount_is_required()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Report(tool, "card", Photo()),
            Report(tool, "card", Photo()));
        var reports = await ReportsAsync(site.Company.Client);

        var noAmount = await DecideAsync(site, reports[0].Id,
            new DamageDecision { Status = "closed", Payer = "worker" });
        var byWorker = await site.WorkerClient.PatchAsJsonAsync($"damage-reports/{reports[0].Id}/decide",
            new DamageDecision { Status = "closed", Payer = "company" });
        var confirmed = await (await DecideAsync(site, reports[0].Id,
            new DamageDecision { Status = "closed", Payer = "worker", Amount = 700 })).ReadAsync<DamageReportDto>();
        var companyPays = await (await DecideAsync(site, reports[1].Id,
            new DamageDecision { Status = "closed", Payer = "company" })).ReadAsync<DamageReportDto>();

        Assert.Equal(HttpStatusCode.BadRequest, noAmount.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byWorker.StatusCode);
        Assert.Equal(700, confirmed.Amount);
        Assert.Null(companyPays.Amount);
        var debt = Assert.Single(await LiabilitiesAsync(site.Worker.Id), l => l.Status == ToolLiabilityStatus.Damaged);
        Assert.Equal(700, debt.CompensationAmount);
        // Репорт лишається в історії, працівник дістає сповіщення.
        Assert.Equal(2, (await ReportsAsync(site.WorkerClient)).Count);
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(2, await context.NotificationOutbox.AsNoTracking()
            .CountAsync(x => x.DedupKey == $"damage:{reports[0].Id}" || x.DedupKey == $"damage:{reports[1].Id}"));
    }

    [Fact]
    public async Task A_rejected_report_frees_the_holder_and_the_worker_is_told()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Report(tool, "card", Photo()));
        var report = Assert.Single(await ReportsAsync(site.Company.Client));

        (await DecideAsync(site, report.Id, new DamageDecision { Status = "rejected" })).EnsureSuccessStatusCode();

        Assert.Equal(ToolLiabilityStatus.Open, Assert.Single(await LiabilitiesAsync(site.Worker.Id)).Status);
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await context.NotificationOutbox.AsNoTracking().AnyAsync(x => x.DedupKey == $"damage:{report.Id}"));
    }

    [Fact]
    public async Task The_next_taker_is_warned_blames_the_previous_holder_and_confirms_knowing()
    {
        var site = await SiteAsync();
        var (next, nextClient) = await site.Company.AddUserAsync("worker");
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Action(SyncActionTypes.ToolReturn,
            new SyncActionData { ToolId = tool, LocationId = site.Location }, Photo()));

        var taken = await SyncAsync(nextClient, Take(site, tool), Report(tool, "take", Photo()));
        var warned = (await SyncAsync(nextClient)).Changed.DamageReports.Single(r => r.ToolId == tool);
        var known = await SyncAsync(nextClient, Action(SyncActionTypes.DamageAcknowledge,
            new SyncActionData { DamageReportId = warned.Id }));
        var details = await (await site.Company.Client.GetAsync($"damage-reports/{warned.Id}"))
            .ReadAsync<DamageReportDetailsDto>();
        var holders = await (await nextClient.GetAsync($"tools/{tool}/holders")).ReadAsync<List<DamageChainLink>>();

        Assert.All(taken.Results, r => Assert.Equal("applied", r.Status));
        Assert.Equal(site.Worker.Id, warned.ResponsibleUserId);
        Assert.Equal("applied", known.Results[0].Status);
        Assert.Contains(next.Id, details.AcknowledgedBy);
        Assert.Equal(1500m, details.ItemPrice);
        Assert.Equal(2, details.Chain.Count);
        Assert.NotNull(details.Chain[1].TakePhotoSessionId);
        Assert.NotNull(details.Chain[1].ReturnPhotoSessionId);
        Assert.Equal(new[] { next.Id, site.Worker.Id }, holders.Select(h => h.UserId));
    }

    [Fact]
    public async Task Another_company_sees_neither_reports_nor_holders()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Report(tool, "card", Photo()));
        var report = Assert.Single(await ReportsAsync(site.Company.Client));
        var stranger = await TestCompany.RegisterAsync(factory);

        var details = await stranger.Client.GetAsync($"damage-reports/{report.Id}");
        var decide = await stranger.Client.PatchAsJsonAsync($"damage-reports/{report.Id}/decide",
            new DamageDecision { Status = "rejected" });
        var acknowledge = await stranger.Client.PostAsync($"damage-reports/{report.Id}/acknowledge", null);
        var holders = await (await stranger.Client.GetAsync($"tools/{tool}/holders"))
            .ReadAsync<List<DamageChainLink>>();

        Assert.Equal(HttpStatusCode.NotFound, details.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, decide.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, acknowledge.StatusCode);
        Assert.Empty(holders);
        Assert.Empty(await ReportsAsync(stranger.Client));
    }

    [Theory]
    [InlineData("worker", 100, 1)]
    [InlineData("company", 0, 0)]
    public async Task Damage_confirmed_in_debts_and_then_in_the_report_is_one_debt(string payer, int owes, int debts)
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Action(SyncActionTypes.ToolReturn, new SyncActionData
        { ToolId = tool, LocationId = site.Location, Damaged = true, DamageNote = "погнутий патрон" }, Photo(), Photo("damage")));
        var liability = Assert.Single(await LiabilitiesAsync(site.Worker.Id));
        (await site.Company.Client.PatchAsJsonAsync($"tool-valuations/liabilities/{liability.Id.Value}/damaged",
            new { compensationAmount = 100 })).EnsureSuccessStatusCode();
        var report = Assert.Single(await ReportsAsync(site.Company.Client));

        (await DecideAsync(site, report.Id, new DamageDecision
        { Status = "closed", Payer = payer, Amount = payer == "worker" ? 100 : null })).EnsureSuccessStatusCode();

        var open = (await LiabilitiesAsync(site.Worker.Id)).Where(l => l.ClosedAt == null).ToList();
        Assert.Equal((debts, (decimal)owes), (open.Count, open.Sum(l => l.CompensationAmount ?? 0)));
    }

    /// <summary>Повернуто пошкодженим, і борг на 100 підтверджено в «Боргах»; репорт ще без рішення.</summary>
    private async Task<(Site Site, Guid Tool, Guid Debt, Guid Report)> ConfirmedAsync()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Action(SyncActionTypes.ToolReturn, new SyncActionData
        { ToolId = tool, LocationId = site.Location, Damaged = true, DamageNote = "погнутий патрон" }, Photo(), Photo("damage")));
        var debt = Assert.Single(await LiabilitiesAsync(site.Worker.Id)).Id.Value;
        (await site.Company.Client.PatchAsJsonAsync($"tool-valuations/liabilities/{debt}/damaged",
            new { compensationAmount = 100 })).EnsureSuccessStatusCode();
        return (site, tool, debt, Assert.Single(await ReportsAsync(site.Company.Client)).Id);
    }

    [Theory]
    [InlineData("closed", "company", null, 1)]
    [InlineData("closed", null, null, 1)]
    [InlineData("rejected", null, null, 1)]
    [InlineData("closed", "worker", 50, 2)]
    public async Task A_decision_does_not_touch_a_debt_for_something_else(string status, string? payer, int? amount, int debts)
    {
        var site = await SiteAsync();
        var (_, next) = await site.Company.AddUserAsync("worker");
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Action(SyncActionTypes.ToolReturn,
            new SyncActionData { ToolId = tool, LocationId = site.Location }, Photo()));
        var assignment = Assert.Single(await LiabilitiesAsync(site.Worker.Id)).ToolAssignmentId.Value;
        (await site.Company.Client.PostAsJsonAsync("tool-valuations/liabilities",
            new CreateToolLiabilityDto(assignment, false, 500, "загублений кейс"))).EnsureSuccessStatusCode();
        await SyncAsync(next, Take(site, tool), Report(tool, "take", Photo()));

        (await DecideAsync(site, Assert.Single(await ReportsAsync(site.Company.Client)).Id,
            new DamageDecision { Status = status, Payer = payer, Amount = amount })).EnsureSuccessStatusCode();

        var open = (await LiabilitiesAsync(site.Worker.Id)).Where(l => l.ClosedAt == null).ToList();
        Assert.Equal(debts, open.Count);
        Assert.Single(open, l => l.CompensationAmount == 500 && l.Note == "загублений кейс");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("company")]
    public async Task Closing_the_report_keeps_the_debt_whose_receipt_waits_for_review(string? payer)
    {
        var (site, _, debt, report) = await ConfirmedAsync();
        var claim = await SyncAsync(site.WorkerClient, Action(SyncActionTypes.LiabilityClaim,
            new SyncActionData { LiabilityId = debt, Description = "Оплатив" }, Photo("receipt")));
        Assert.Equal("applied", claim.Results.Single().Status);

        (await DecideAsync(site, report, new DamageDecision { Status = "closed", Payer = payer })).EnsureSuccessStatusCode();

        Assert.True((await LiabilitiesAsync(site.Worker.Id)).Single().IsDebt);
        (await site.Company.Client.PatchAsJsonAsync($"tool-valuations/liabilities/{debt}/compensate",
            new { amount = 100 })).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Closing_the_report_without_a_payer_keeps_the_debt_confirmed_before()
    {
        var (site, _, _, report) = await ConfirmedAsync();

        (await DecideAsync(site, report, new DamageDecision { Status = "closed" })).EnsureSuccessStatusCode();

        var after = Assert.Single(await ReportsAsync(site.Company.Client), r => r.Id == report);
        Assert.Equal(("worker", 100m), (after.Payer, after.Amount));
        Assert.Equal(100, Assert.Single(await LiabilitiesAsync(site.Worker.Id), l => l.IsDebt).CompensationAmount);
    }

    [Fact]
    public async Task A_damage_already_paid_for_is_not_charged_again()
    {
        var (site, _, debt, report) = await ConfirmedAsync();
        (await site.Company.Client.PatchAsJsonAsync($"tool-valuations/liabilities/{debt}/compensate",
            new { amount = 100 })).EnsureSuccessStatusCode();

        (await DecideAsync(site, report, new DamageDecision { Status = "closed", Payer = "worker", Amount = 100 }))
            .EnsureSuccessStatusCode();

        Assert.DoesNotContain(await LiabilitiesAsync(site.Worker.Id), l => l.ClosedAt == null);
        Assert.NotNull(Assert.Single(await ReportsAsync(site.Company.Client), r => r.Id == report).PaidAt);
    }

    [Theory]
    [InlineData("company", 0)]
    [InlineData("worker", 70)]
    public async Task A_new_damage_after_a_deleted_debt_is_decided_as_usual(string payer, int owes)
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Report(tool, "card", Photo()));
        var first = Assert.Single(await ReportsAsync(site.Company.Client)).Id;
        (await DecideAsync(site, first, new DamageDecision { Status = "closed", Payer = "worker", Amount = 100 })).EnsureSuccessStatusCode();
        var debt = (await LiabilitiesAsync(site.Worker.Id)).Single(l => l.IsDebt).Id.Value;
        (await site.Company.Client.DeleteAsync($"tool-valuations/liabilities/{debt}")).EnsureSuccessStatusCode();

        await SyncAsync(site.WorkerClient, Report(tool, "card", Photo()));
        var second = (await ReportsAsync(site.Company.Client)).Single(r => r.Id != first).Id;
        (await DecideAsync(site, second, new DamageDecision
        { Status = "closed", Payer = payer, Amount = payer == "worker" ? 70 : null })).EnsureSuccessStatusCode();

        var open = (await LiabilitiesAsync(site.Worker.Id)).Where(l => l.ClosedAt == null).ToList();
        Assert.DoesNotContain(open, l => l.Status == ToolLiabilityStatus.DamageReported);
        Assert.Equal(owes, open.Where(l => l.IsDebt).Sum(l => l.CompensationAmount ?? 0));
    }

    [Fact]
    public async Task Two_different_damages_of_one_tool_stay_two_debts()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Report(tool, "card", Photo()), Report(tool, "card", Photo()));

        foreach (var report in await ReportsAsync(site.Company.Client))
            (await DecideAsync(site, report.Id, new DamageDecision { Status = "closed", Payer = "worker", Amount = 100 }))
                .EnsureSuccessStatusCode();

        Assert.Equal(200, (await LiabilitiesAsync(site.Worker.Id)).Where(l => l.ClosedAt == null)
            .Sum(l => l.CompensationAmount ?? 0));
    }

    [Fact]
    public async Task A_damaged_return_lands_in_the_same_list_of_reports()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, tool), Action(SyncActionTypes.ToolReturn,
            new SyncActionData
            {
                ToolId = tool,
                LocationId = site.Location,
                Damaged = true,
                DamageNote = "погнутий патрон"
            }, Photo(), Photo("damage")));

        var report = Assert.Single(await ReportsAsync(site.Company.Client));
        (await DecideAsync(site, report.Id, new DamageDecision { Status = "closed", Payer = "worker", Amount = 100 }))
            .EnsureSuccessStatusCode();

        Assert.Equal(("return", "погнутий патрон"), (report.Stage, report.Description));
        // Та сама відповідальність, а не друга поряд.
        var debt = Assert.Single(await LiabilitiesAsync(site.Worker.Id));
        Assert.Equal((ToolLiabilityStatus.Damaged, 100m), (debt.Status, debt.CompensationAmount!.Value));
    }

    [Fact]
    public async Task History_is_filtered_by_the_server()
    {
        var site = await SiteAsync();
        var first = await ToolAsync(site);
        var second = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, Take(site, first), Take(site, second));

        var response = await site.Company.Client.GetAsync($"tool-assignments?toolId={first}&_start=0&_end=10");
        var issued = await (await site.Company.Client.GetAsync("tool-assignments?state=issued"))
            .ReadAsync<List<ToolAssignmentDto>>();

        Assert.Equal(first, Assert.Single(await response.ReadAsync<List<ToolAssignmentDto>>()).ToolId);
        Assert.EndsWith("/1", response.Content.Headers.GetValues("Content-Range").Single());
        Assert.Equal(2, issued.Count);
    }

    private async Task<(Guid Vehicle, Guid Category)> VehicleAsync(Site site)
    {
        var client = site.Company.Client;
        var category = (await (await client.GetAsync("vehicle-categories")).ReadAsync<List<JsonElement>>())
            .First(c => c.GetProperty("title").GetString() == "бетонозмішувач").GetProperty("id").GetGuid();
        var status = await IdOfAsync(client, "vehicle-statuses", "в роботі");
        var vehicle = await CreatedIdAsync(client, "vehicles", new CreateVehicleDto(
            category, status, null, null, $"BM{Random.Shared.Next(1000, 9999)}XX", null, 2020, 100m));
        return (vehicle, category);
    }

    [Fact]
    public async Task A_vehicle_accident_alerts_admins_and_the_debt_appears_only_with_an_amount()
    {
        var site = await SiteAsync();
        var (vehicle, _) = await VehicleAsync(site);
        var sides = new[] { Photo("front"), Photo("back"), Photo("left"), Photo("right"), Photo("dashboard") };
        await SyncAsync(site.WorkerClient, Action(SyncActionTypes.VehicleTake, new SyncActionData
        {
            VehicleId = vehicle,
            LocationId = site.Location,
            Usage = 10
        }, sides));

        var sent = await SyncAsync(site.WorkerClient, Action(SyncActionTypes.DamageReport, new SyncActionData
        {
            VehicleId = vehicle,
            Stage = "card",
            Severity = "broken",
            ReportType = "accident",
            Description = "зіткнення",
            Place = "вул. Довга",
            Usage = 20
        }, Photo()));
        var report = Assert.Single(await ReportsAsync(site.Company.Client));
        var checking = await (await DecideAsync(site, report.Id, new DamageDecision { Status = "checking" }))
            .ReadAsync<DamageReportDto>();
        var repair = await (await DecideAsync(site, report.Id, new DamageDecision
        {
            Status = "repair",
            Payer = "worker",
            Amount = 5000,
            RepairCost = 12000
        })).ReadAsync<DamageReportDto>();

        Assert.Equal("applied", sent.Results[0].Status);
        Assert.Equal(("accident", "вул. Довга", 20m), (report.Type, report.Place, report.Usage!.Value));
        Assert.Null(checking.Amount);
        Assert.Equal((5000m, 12000m), (repair.Amount!.Value, repair.RepairCost!.Value));
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await context.NotificationOutbox.AsNoTracking()
            .AnyAsync(x => x.DedupKey.StartsWith($"accident:{report.Id}:")));
    }

    [Fact]
    public async Task A_vehicle_debt_is_corrected_in_the_report_until_it_is_paid()
    {
        var site = await SiteAsync();
        var (vehicle, _) = await VehicleAsync(site);
        await SyncAsync(site.WorkerClient, Action(SyncActionTypes.VehicleTake,
            new SyncActionData { VehicleId = vehicle, LocationId = site.Location, Usage = 10 },
            Photo("front"), Photo("back"), Photo("left"), Photo("right"), Photo("dashboard")));
        await SyncAsync(site.WorkerClient, Action(SyncActionTypes.DamageReport, new SyncActionData
        { VehicleId = vehicle, Stage = "card", Severity = "partial", ReportType = "accident", Description = "подряпина" }, Photo()));
        var report = Assert.Single(await ReportsAsync(site.Company.Client)).Id;
        async Task<DamageReportDto> SetAsync(decimal? amount, bool paid = false) => await (await DecideAsync(site, report,
            new DamageDecision { Status = "closed", Payer = "worker", Amount = amount, Paid = paid })).ReadAsync<DamageReportDto>();
        await SetAsync(5000);

        Assert.Equal(3000, (await SetAsync(3000)).Amount);
        Assert.NotNull((await SetAsync(null, paid: true)).PaidAt);
        Assert.Equal(3000, (await SetAsync(1)).Amount);
    }

    [Fact]
    public async Task What_an_administrator_decides_about_themselves_needs_attention()
    {
        var site = await SiteAsync();
        var (admin, client) = await site.Company.AddUserAsync("admin");
        var (vehicle, _) = await VehicleAsync(site);
        var tool = await ToolAsync(site);
        SyncActionDto Fuel() => Action(SyncActionTypes.FuelAdd,
            new SyncActionData { VehicleId = vehicle, FuelKind = "Diesel", Liters = 40, Amount = 2100 }, Photo("receipt"));
        await SyncAsync(client, Take(site, tool), Report(tool, "card", Photo()), Fuel());
        await SyncAsync(site.WorkerClient, Fuel());
        var fuel = await (await client.GetAsync("fuel-logs")).ReadAsync<List<FuelLogDto>>();
        foreach (var log in fuel)
            (await client.PatchAsJsonAsync($"fuel-logs/{log.Id}/approve", new { })).EnsureSuccessStatusCode();
        var report = Assert.Single(await ReportsAsync(client)).Id;
        (await client.PatchAsJsonAsync($"damage-reports/{report}/decide",
            new DamageDecision { Status = "closed", Payer = "company" })).EnsureSuccessStatusCode();

        var flags = (await (await client.GetAsync("attention-flags?open=true")).ReadAsync<List<AttentionFlagDto>>())
            .Where(f => f.Code == "self_approved").Select(f => (f.SubjectType, f.SubjectId)).ToHashSet();

        Assert.Equal([("damage_report", report), ("fuel_log", fuel.Single(f => f.UserId == admin.Id).Id)],
            flags.OrderBy(f => f.SubjectType));
    }

    [Fact]
    public async Task The_company_sets_required_sides_and_picks_contours_only_the_developer_adds()
    {
        var site = await SiteAsync();
        var client = site.Company.Client;
        var (vehicle, category) = await VehicleAsync(site);
        var set = await (await site.WorkerClient.GetAsync("contours")).ReadAsync<ContourSetDto>();
        var front = set.Contours.First(c => c.Kind == "vehicle" && c.Side == "front");
        var drill = set.Contours.First(c => c.Kind == "tool");
        var toolType = await IdOfAsync(client, "tool-types", "дриль");

        var byOwner = await client.PostAsJsonAsync("contours", new SaveContourDto("tool", "x", "any", "M 0 0 L 1 1"));
        var developer = await site.Company.LoginAsync(ApiFactory.AppDeveloperEmail);
        var script = await developer.PostAsJsonAsync("contours",
            new SaveContourDto("tool", "x", "any", "<script>"));
        var added = await (await developer.PostAsJsonAsync("contours",
            new SaveContourDto("tool", "Лобзик", "any", "M 0 0 L 10 10 Z"))).ReadAsync<ContourDto>();
        (await client.PutAsJsonAsync($"modules/{ModuleNames.CameraContours}", new SetCompanyModuleDto(true)))
            .EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync($"contours/vehicle-categories/{category}", new SetCategoryContoursDto(
            ["front", "back"], new Dictionary<string, Guid?> { ["front"] = front.Id }))).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync($"contours/tool-types/{toolType}", new SetToolTypeContourDto(added.Id)))
            .EnsureSuccessStatusCode();
        var foreign = await client.PutAsJsonAsync($"contours/tool-types/{toolType}",
            new SetToolTypeContourDto(front.Id));
        var after = (await SyncAsync(site.WorkerClient)).Contours!;
        var taken = await SyncAsync(site.WorkerClient, Action(SyncActionTypes.VehicleTake,
            new SyncActionData { VehicleId = vehicle, LocationId = site.Location, Usage = 1 },
            Photo("front"), Photo("back")));
        (await developer.DeleteAsync($"contours/{added.Id}")).EnsureSuccessStatusCode();

        Assert.True(set.Contours.Count >= 21);
        Assert.NotEmpty(drill.Path);
        Assert.Equal(HttpStatusCode.Forbidden, byOwner.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, script.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Contains(after.Choices, c => c.VehicleCategoryId == category && c.ContourId == front.Id);
        Assert.Contains(after.Choices, c => c.ToolTypeId == toolType && c.ContourId == added.Id);
        Assert.Equal(["front", "back"], Assert.Single(after.Rules).Sides);
        // Обов'язкові лише дві вибрані сторони.
        Assert.Equal("applied", taken.Results[0].Status);
    }

    [Fact]
    public async Task Every_type_has_a_silhouette_until_the_company_picks_its_own()
    {
        var site = await SiteAsync();
        var client = site.Company.Client;
        async Task<ContourSetDto> SetAsync() =>
            await (await site.WorkerClient.GetAsync("contours")).ReadAsync<ContourSetDto>();
        // Лише системні типи: у спільній тестовій базі є й дописані іншими тестами.
        async Task<List<Guid>> IdsAsync(string list, params string[] titles)
        {
            var all = await (await client.GetAsync(list)).ReadAsync<List<JsonElement>>();
            return titles.Select(title => all.First(x => x.GetProperty("title").GetString() == title)
                .GetProperty("id").GetGuid()).ToList();
        }

        var toolTypes = await IdsAsync("tool-types", "дриль", "шуруповерт", "перфоратор", "болгарка", "пила",
            "молоток", "викрутка", "бетономішалка", "тример");
        var categories = await IdsAsync("vehicle-categories", "бус", "мікроавтобус", "вантажівка",
            "сідловий тягач", "самоскид", "фургон", "легковий", "причіп", "напівпричіп", "автокран", "автовишка",
            "бетонозмішувач", "екскаватор", "екскаватор-навантажувач", "бульдозер", "фронтальний навантажувач",
            "автогрейдер", "каток", "трактор");
        var saw = await IdOfAsync(client, "tool-types", "пила");
        var excavator = await IdOfAsync(client, "vehicle-categories", "екскаватор");

        var set = await SetAsync();
        var drill = set.Contours.Single(c => c.Kind == "tool" && c.Title == "Дриль");
        (await client.PutAsJsonAsync($"contours/tool-types/{saw}", new SetToolTypeContourDto(drill.Id)))
            .EnsureSuccessStatusCode();
        var chosen = await SetAsync();
        (await client.PutAsJsonAsync($"contours/tool-types/{saw}", new SetToolTypeContourDto(null)))
            .EnsureSuccessStatusCode();
        var cleared = await SetAsync();

        string Title(ContourSetDto from, Guid id) => from.Contours.Single(c => c.Id == id).Title;
        Assert.All(toolTypes, type => Assert.Single(set.Choices, c => c.ToolTypeId == type && c.IsDefault));
        Assert.All(categories, category => Assert.Equal(["back", "front", "left", "right"],
            set.Choices.Where(c => c.VehicleCategoryId == category && c.IsDefault)
                .Select(c => c.Side).Order()));
        Assert.Equal("Екскаватор", Title(set,
            set.Choices.Single(c => c.VehicleCategoryId == excavator && c.Side == "left").ContourId));
        var own = Assert.Single(chosen.Choices, c => c.ToolTypeId == saw);
        Assert.Equal((drill.Id, false), (own.ContourId, own.IsDefault));
        Assert.Equal("Пила", Title(cleared, Assert.Single(cleared.Choices, c => c.ToolTypeId == saw).ContourId));
    }
}
