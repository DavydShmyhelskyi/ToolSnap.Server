using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Api.DTOs;
using Application.Common.Interfaces.Services;
using Application.Entities.Sync;
using Domain.Models.Modules;
using Domain.Models.ToolLiabilities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Борги за інструмент: скільки винен працівник після звичайних дій у різному порядку й чи всюди сума однакова.</summary>
[Collection(ApiCollection.Name)]
public class DebtRulesTests(ApiFactory factory)
{
    private const string Pixel =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    private sealed record Site(TestCompany Company, UserDto Worker, HttpClient WorkerClient, Guid Location)
    {
        public HttpClient Admin => Company.Client;
    }

    // ---------------------------------------------------------------- помічники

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

    private static async Task<Guid> ToolAsync(HttpClient admin, decimal price = 1500m) =>
        await CreatedIdAsync(admin, "tools", new CreateToolDto(
            await IdOfAsync(admin, "tool-types", "дриль"), null, null,
            await IdOfAsync(admin, "tool-statuses", "доступний"), $"sn-{Guid.NewGuid():N}"[..12], price));

    private static SyncFileDto Photo(string kind = "photo") => new(kind, "p.png", "image/png", Pixel);

    private static SyncActionDto Act(string type, SyncActionData data, params SyncFileDto[] files) =>
        new(Guid.NewGuid(), type, DateTime.UtcNow, null, data, files);

    private static async Task<SyncResponseDto> SyncAsync(HttpClient client, params SyncActionDto[] actions) =>
        await (await client.PostAsJsonAsync("sync", new SyncRequestDto(null, actions))).ReadAsync<SyncResponseDto>();

    private static async Task DoAsync(HttpClient client, params SyncActionDto[] actions)
    {
        var answer = await SyncAsync(client, actions);
        Assert.Equal(string.Join(",", actions.Select(_ => "applied:")),
            string.Join(",", answer.Results.Select(r => $"{r.Status}:{r.Error}")));
    }

    private static SyncActionDto Take(Site site, Guid tool) => Act(SyncActionTypes.ToolTake,
        new SyncActionData { ToolId = tool, LocationId = site.Location, Latitude = 50, Longitude = 30 }, Photo());

    private static SyncActionDto Return(Site site, Guid tool, string? damage = null) => Act(SyncActionTypes.ToolReturn,
        new SyncActionData { ToolId = tool, LocationId = site.Location, Damaged = damage is not null, DamageNote = damage },
        damage is null ? [Photo()] : [Photo(), Photo("damage")]);

    private static SyncActionDto Report(Guid tool, string stage = "card", string text = "тріснув корпус") =>
        Act(SyncActionTypes.DamageReport, new SyncActionData
        { ToolId = tool, Stage = stage, Severity = "partial", Description = text }, Photo());

    private static async Task HandOverAsync(HttpClient from, Guid tool, Guid toUser, HttpClient to)
    {
        await DoAsync(from, Act(SyncActionTypes.ToolTransfer, new SyncActionData { ToolId = tool, ToUserId = toUser }));
        var pending = (await SyncAsync(to)).Changed.Transfers.Single(t => t.Status == "Pending" && t.ToUserId == toUser);
        await DoAsync(to, Act(SyncActionTypes.TransferAccept, new SyncActionData { TransferId = pending.Id }, Photo()));
    }

    private static async Task<List<DamageReportDto>> ReportsAsync(Site site) =>
        (await (await site.Admin.GetAsync("damage-reports")).ReadAsync<List<DamageReportDto>>())
            .OrderBy(r => r.ReportedAt).ToList();

    private static Task<HttpResponseMessage> DecideAsync(Site site, Guid report, DamageDecision decision) =>
        site.Admin.PatchAsJsonAsync($"damage-reports/{report}/decide", decision);

    private static async Task<DamageReportDto> DecidedAsync(Site site, Guid report, string payer, decimal? amount = null,
        string status = "closed") =>
        await (await DecideAsync(site, report, new DamageDecision { Status = status, Payer = payer, Amount = amount }))
            .ReadAsync<DamageReportDto>();

    private static async Task<List<ToolLiabilityDto>> DebtBookAsync(Site site, Guid worker) =>
        (await (await site.Admin.GetAsync($"tool-valuations/liabilities/worker/{worker}"))
            .ReadAsync<List<ToolLiabilityDto>>()).OrderBy(l => l.CreatedAt).ToList();

    private static Task<HttpResponseMessage> LiabilityAsync(Site site, Guid id, string action, decimal? amount = null) =>
        site.Admin.PatchAsJsonAsync($"tool-valuations/liabilities/{id}/{action}", action switch
        {
            "compensate" => (object)new { amount },
            "damaged" or "lost" => new { compensationAmount = amount },
            _ => new { note = (string?)null }
        });

    private static async Task SetAsync(Site site, Guid id, string action, decimal? amount = null) =>
        await (await LiabilityAsync(site, id, action, amount)).ReadAsync<ToolLiabilityDto>();

    private static async Task<List<ToolLiabilityAttentionDto>> AttentionAsync(Site site) =>
        await (await site.Admin.GetAsync("tool-valuations/liabilities/attention"))
            .ReadAsync<List<ToolLiabilityAttentionDto>>();

    /// <summary>Борг працівника; усі місця, де його видно, мають показати те саме.</summary>
    private static async Task<decimal> OwesAsync(Site site, Guid? workerId = null, HttpClient? phone = null)
    {
        var worker = workerId ?? site.Worker.Id;
        phone ??= site.WorkerClient;
        var own = await (await phone.GetAsync($"tool-valuations/worker/{worker}/debt")).ReadAsync<WorkerDebtStatsDto>();
        var list = await (await site.Admin.GetAsync($"tool-valuations/liabilities/worker/{worker}/debts"))
            .ReadAsync<List<ToolLiabilityDto>>();
        var card = await (await site.Admin.GetAsync($"statistics/workers/{worker}")).ReadAsync<WorkerCardDto>();
        var row = (await (await site.Admin.GetAsync("statistics/workers")).ReadAsync<List<WorkerStatsDto>>())
            .Single(w => w.UserId == worker);
        var snapshot = (await SyncAsync(phone)).Changed.Liabilities.Where(l => l.IsDebt).ToList();
        var mine = (await (await phone.GetAsync($"tool-valuations/worker/{worker}/liabilities"))
            .ReadAsync<List<ToolLiabilityDto>>()).Where(l => l.IsDebt).ToList();
        var all = await (await site.Admin.GetAsync("tool-valuations/liabilities/debts")).ReadAsync<List<ToolLiabilityDto>>();
        var company = await (await site.Admin.GetAsync("statistics/company")).ReadAsync<CompanyStatsDto>();

        static (decimal, int) Sum(IReadOnlyCollection<ToolLiabilityDto> items) =>
            (items.Sum(l => l.CompensationAmount ?? l.PriceAtAssignment), items.Count);
        var expected = (own.TotalDebt, own.Count);
        Assert.Equal(expected, Sum(list));
        Assert.Equal(expected, (card.Worker.DebtAmount, card.Worker.DebtCount));
        Assert.Equal(expected, (row.DebtAmount, row.DebtCount));
        Assert.Equal(expected, Sum(snapshot));
        Assert.Equal(expected, Sum(mine));
        Assert.Equal(Sum(all), (company.DebtAmount, company.DebtCount));
        return own.TotalDebt;
    }

    private static async Task<(decimal Value, int Count)> OnHandsAsync(Site site, Guid worker)
    {
        var stats = await (await site.Admin.GetAsync($"tool-valuations/worker/{worker}")).ReadAsync<WorkerOnHandsStatsDto>();
        return (stats.TotalValue, stats.ToolCount);
    }

    private static SyncActionDto Claim(Guid liability) => Act(SyncActionTypes.LiabilityClaim,
        new SyncActionData { LiabilityId = liability, Description = "сплачено" }, Photo("receipt"));

    // ---------------------------------------------------------------- борги й репорти

    [Fact]
    public async Task After_a_deleted_debt_the_next_damage_of_the_tool_is_one_debt()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site.Admin);
        await DoAsync(site.WorkerClient, Take(site, tool), Report(tool));
        await DecidedAsync(site, Assert.Single(await ReportsAsync(site)).Id, "worker", 100);
        var debt = Assert.Single(await DebtBookAsync(site, site.Worker.Id));
        (await site.Admin.DeleteAsync($"tool-valuations/liabilities/{debt.Id}")).EnsureSuccessStatusCode();
        Assert.Equal(0m, await OwesAsync(site));

        await DoAsync(site.WorkerClient, Return(site, tool, "зламана кнопка"));
        await DecidedAsync(site, (await ReportsAsync(site))[1].Id, "worker", 50);
        Assert.Equal(50m, await OwesAsync(site));

        // Те, що лишилося в «Боргах» чекати підтвердження, — те саме пошкодження.
        foreach (var waiting in await AttentionAsync(site))
            await SetAsync(site, waiting.Liability.Id, "damaged", 50);
        Assert.Equal(50m, await OwesAsync(site));
    }

    [Theory]
    [InlineData("rejected", null)]
    [InlineData("closed", "company")]
    public async Task A_report_can_be_dismissed_after_the_tool_went_away_and_came_back(string status, string? payer)
    {
        var site = await SiteAsync();
        var (other, otherClient) = await site.Company.AddUserAsync("worker");
        var tool = await ToolAsync(site.Admin);
        await DoAsync(site.WorkerClient, Take(site, tool), Report(tool));
        await HandOverAsync(site.WorkerClient, tool, other.Id, otherClient);
        await HandOverAsync(otherClient, tool, site.Worker.Id, site.WorkerClient);

        var report = Assert.Single(await ReportsAsync(site)).Id;
        HttpResponseMessage? answer = null;
        var crash = await Record.ExceptionAsync(async () =>
            answer = await DecideAsync(site, report, new DamageDecision { Status = status, Payer = payer }));

        Assert.Equal((null, HttpStatusCode.OK), (crash?.GetBaseException().Message, answer?.StatusCode));
        Assert.Equal((1500m, 1), await OnHandsAsync(site, site.Worker.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_previous_holders_debt_can_be_deleted_while_another_holds_the_tool(bool nextReported)
    {
        var site = await SiteAsync();
        var (other, otherClient) = await site.Company.AddUserAsync("worker");
        var tool = await ToolAsync(site.Admin);
        await DoAsync(site.WorkerClient, Take(site, tool), Report(tool));
        await HandOverAsync(site.WorkerClient, tool, other.Id, otherClient);
        await DecidedAsync(site, Assert.Single(await ReportsAsync(site)).Id, "worker", 100);
        if (nextReported) await DoAsync(otherClient, Report(tool, text: "ще одне"));
        var debt = Assert.Single(await DebtBookAsync(site, site.Worker.Id));

        var answer = await site.Admin.DeleteAsync($"tool-valuations/liabilities/{debt.Id}");

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal(0m, await OwesAsync(site));
        // Інструмент в іншого: за першим нічого не числиться.
        Assert.Equal((0m, 0), await OnHandsAsync(site, site.Worker.Id));
    }

    [Theory]
    [InlineData("reject-damage")]
    [InlineData("compensate")]
    [InlineData("write-off")]
    public async Task The_holder_stays_responsible_after_a_damage_is_settled_in_debts(string settle)
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site.Admin);
        await DoAsync(site.WorkerClient, Take(site, tool), Report(tool));
        var record = Assert.Single(await DebtBookAsync(site, site.Worker.Id));
        if (settle != "reject-damage") await SetAsync(site, record.Id, "damaged", 100);
        async Task<int> OpenAsync() => (await DebtBookAsync(site, site.Worker.Id)).Count(l => l.IsOpen);
        Assert.Equal(1, await OpenAsync());

        await SetAsync(site, record.Id, settle);

        // Інструмент досі в працівника, тож відкритий запис відповідальності має лишитися.
        Assert.Equal(1, await OpenAsync());
    }

    [Fact]
    public async Task A_rejected_report_leaves_no_debt_or_is_refused()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site.Admin);
        await DoAsync(site.WorkerClient, Take(site, tool), Report(tool));
        var report = Assert.Single(await ReportsAsync(site)).Id;
        await DecidedAsync(site, report, "worker", 100);

        var answer = await DecideAsync(site, report, new DamageDecision { Status = "rejected" });

        var now = Assert.Single(await ReportsAsync(site));
        var owes = await OwesAsync(site);
        Assert.Equal(answer.IsSuccessStatusCode ? ("rejected", 0m) : ("closed", 100m), (now.Status, owes));
    }

    [Theory]
    [InlineData("worker", 150)]
    [InlineData("company", 100)]
    public async Task A_debt_added_by_hand_survives_the_decision_about_another_damage(string payer, int expected)
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site.Admin);
        await DoAsync(site.WorkerClient, Take(site, tool));
        var record = Assert.Single(await DebtBookAsync(site, site.Worker.Id));
        // Адміністратор сам записав перше пошкодження, репорту про нього немає.
        await SetAsync(site, record.Id, "damaged", 100);
        await DoAsync(site.WorkerClient, Return(site, tool, "інше пошкодження"));

        await DecidedAsync(site, Assert.Single(await ReportsAsync(site)).Id, payer, payer == "worker" ? 50 : null);

        Assert.Equal((decimal)expected, await OwesAsync(site));
    }

    [Fact]
    public async Task A_debt_can_be_added_to_the_receiver_while_the_sender_still_owes()
    {
        var site = await SiteAsync();
        var (other, otherClient) = await site.Company.AddUserAsync("worker");
        var tool = await ToolAsync(site.Admin);
        await DoAsync(site.WorkerClient, Take(site, tool), Report(tool));
        await HandOverAsync(site.WorkerClient, tool, other.Id, otherClient);
        await DecidedAsync(site, Assert.Single(await ReportsAsync(site)).Id, "worker", 100);
        await DoAsync(otherClient, Return(site, tool));
        var assignment = Assert.Single(await DebtBookAsync(site, other.Id)).ToolAssignmentId;

        var answer = await site.Admin.PostAsJsonAsync("tool-valuations/liabilities",
            new CreateToolLiabilityDto(assignment, false, 70, null));

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal(70m, await OwesAsync(site, other.Id, otherClient));
    }

    [Fact]
    public async Task Both_holders_reports_closed_at_the_companys_cost_leave_nothing_waiting()
    {
        var site = await SiteAsync();
        var (other, otherClient) = await site.Company.AddUserAsync("worker");
        var tool = await ToolAsync(site.Admin);
        await DoAsync(site.WorkerClient, Take(site, tool), Report(tool));
        await HandOverAsync(site.WorkerClient, tool, other.Id, otherClient);
        await DoAsync(otherClient, Report(tool, text: "друге"));

        foreach (var report in await ReportsAsync(site)) await DecidedAsync(site, report.Id, "company");

        Assert.Empty(await AttentionAsync(site));
    }

    // ---------------------------------------------------------------- очікувано чисто

    [Fact]
    public async Task Replays_and_late_actions_do_not_change_the_debt()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site.Admin);
        var back = Return(site, tool, "погнутий патрон");
        await DoAsync(site.WorkerClient, Take(site, tool), back);
        await SyncAsync(site.WorkerClient, back);
        await SyncAsync(site.WorkerClient, back with { Id = Guid.NewGuid() });
        await DecidedAsync(site, Assert.Single(await ReportsAsync(site)).Id, "worker", 100);
        Assert.Equal(100m, await OwesAsync(site));

        var debt = Assert.Single(await DebtBookAsync(site, site.Worker.Id));
        var claim = Claim(debt.Id);
        await DoAsync(site.WorkerClient, claim);
        await SyncAsync(site.WorkerClient, claim, Claim(debt.Id));
        Assert.Equal(100m, await OwesAsync(site));
        (await site.Admin.PatchAsJsonAsync($"tool-valuations/liabilities/{debt.Id}/claim/reject",
            new RejectToolLiabilityDto("не видно"))).EnsureSuccessStatusCode();
        Assert.Equal(100m, await OwesAsync(site));
        await DoAsync(site.WorkerClient, Claim(debt.Id));
        await SetAsync(site, debt.Id, "compensate", 100);
        Assert.Equal(0m, await OwesAsync(site));

        var late = await SyncAsync(site.WorkerClient, Claim(debt.Id), Return(site, tool, "ще раз"));
        Assert.All(late.Results, r => Assert.Equal("rejected", r.Status));
        Assert.Equal(HttpStatusCode.Conflict, (await LiabilityAsync(site, debt.Id, "compensate", 100)).StatusCode);
        Assert.Equal(0m, await OwesAsync(site));
        Assert.Empty(await AttentionAsync(site));
    }

    [Fact]
    public async Task A_transfer_keeps_the_old_debt_and_the_edited_total_is_the_same_everywhere()
    {
        var site = await SiteAsync();
        var (other, otherClient) = await site.Company.AddUserAsync("worker");
        var tool = await ToolAsync(site.Admin);
        await DoAsync(site.WorkerClient, Take(site, tool), Report(tool));
        await DecidedAsync(site, Assert.Single(await ReportsAsync(site)).Id, "worker", 100);
        await HandOverAsync(site.WorkerClient, tool, other.Id, otherClient);
        (await site.Admin.PutAsJsonAsync($"tools/{tool}", new UpdateToolDto(null, null, null, "sn-new", 3000m)))
            .EnsureSuccessStatusCode();
        var debt = Assert.Single(await DebtBookAsync(site, site.Worker.Id));
        (await site.Admin.PutAsJsonAsync($"tool-valuations/liabilities/{debt.Id}", new UpdateToolLiabilityDto(150, null)))
            .EnsureSuccessStatusCode();
        await SetAsync(site, Assert.Single(await DebtBookAsync(site, other.Id)).Id, "lost");

        Assert.Equal(150m, await OwesAsync(site));
        Assert.Equal(1500m, await OwesAsync(site, other.Id, otherClient));
    }

    [Fact]
    public async Task Deciding_and_confirming_at_once_make_one_debt()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site.Admin);
        await DoAsync(site.WorkerClient, Take(site, tool), Return(site, tool, "погнутий патрон"));
        var report = Assert.Single(await ReportsAsync(site)).Id;
        var debt = Assert.Single(await DebtBookAsync(site, site.Worker.Id)).Id;

        await Task.WhenAll(
            DecideAsync(site, report, new DamageDecision { Status = "closed", Payer = "worker", Amount = 100 }),
            LiabilityAsync(site, debt, "damaged", 100));

        Assert.Equal(100m, await OwesAsync(site));
    }
}
