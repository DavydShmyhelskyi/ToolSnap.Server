using Application.Common.Interfaces.Queries;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.Controllers;
using Api.DTOs;
using Api.Security;
using Application.Common.Interfaces.Services;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>
/// Режим презентації: окрема компанія з прикладами, яку можна скинути, не зачепивши справжніх даних.
/// </summary>
[Collection(ApiCollection.Name)]
public class ShowcaseTests(ApiFactory factory)
{
    private static async Task<ShowcaseDto> OpenAsync(HttpClient client, object? body = null) =>
        await (await client.PostAsJsonAsync("showcase", body ?? new { })).ReadAsync<ShowcaseDto>();

    /// <summary>Клієнт замовника, що показує панель від імені людини з презентації.</summary>
    public static async Task<HttpClient> EnterAsync(TestCompany company, string role = "owner")
    {
        var info = await OpenAsync(company.Client);
        var client = await company.LoginAsync(company.Owner.Email!);
        client.DefaultRequestHeaders.Add(ShowcaseAccess.Header, info.Users.First(u => u.Role == role).Id.ToString());
        return client;
    }

    private static async Task<int> CountAsync(HttpClient client, string list) =>
        (await (await client.GetAsync(list)).ReadAsync<List<JsonElement>>()).Count;

    /// <summary>Кількість рядків кожної таблиці, яких не видно з-під компанії презентації.</summary>
    private async Task<Dictionary<string, (int All, int Own)>> RowsAsync(Guid showcase)
    {
        async Task<Dictionary<string, int>> CountsAsync(Action<Application.Common.Interfaces.ITenantControl> scopeTo)
        {
            using var scope = factory.Services.CreateScope();
            scopeTo(scope.ServiceProvider.GetRequiredService<Application.Common.Interfaces.ITenantControl>());
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var counts = new Dictionary<string, int>();
            foreach (var type in db.Model.GetEntityTypes().Where(t => t.GetDeclaredQueryFilters().Count > 0))
                counts[type.ClrType.Name] = await (Task<int>)typeof(ShowcaseTests)
                    .GetMethod(nameof(TotalAsync), System.Reflection.BindingFlags.NonPublic
                                                   | System.Reflection.BindingFlags.Static)!
                    .MakeGenericMethod(type.ClrType).Invoke(null, [db])!;
            return counts;
        }

        var all = await CountsAsync(t => t.DisableIsolation());
        var own = await CountsAsync(t => t.UseCompany(showcase));
        return all.ToDictionary(x => x.Key, x => (x.Value, own[x.Key]));
    }

    private static Task<int> TotalAsync<T>(ApplicationDbContext db) where T : class => db.Set<T>().CountAsync();

    [Fact]
    public async Task It_opens_a_separate_company_full_of_examples()
    {
        var company = await TestCompany.RegisterAsync(factory);

        var showcase = await EnterAsync(company);

        foreach (var (list, least) in new[]
                 {
                     ("tools", 25), ("tool-assignments", 60), ("vehicles", 8), ("locations", 6), ("users", 7),
                     ("tool-transfers", 2), ("damage-reports", 1), ("work-shifts", 80), ("work-reports", 5),
                     ("rentals", 4), ("fuel-logs", 20)
                 })
            Assert.True(await CountAsync(showcase, list) >= least, list);
        // У справжній компанії від цього нічого не з'явилося.
        Assert.Equal(0, await CountAsync(company.Client, "tools"));
        Assert.Equal(1, await CountAsync(company.Client, "users"));
        var profile = await (await showcase.GetAsync("auth/profile")).ReadAsync<JsonElement>();
        Assert.Equal("Олена Ковальчук", profile.GetProperty("fullName").GetString());
    }

    [Fact]
    public async Task Resetting_restores_the_examples_and_touches_no_other_company()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var neighbour = await TestCompany.RegisterAsync(factory);
        var other = await EnterAsync(neighbour);
        var showcase = await EnterAsync(company);
        Guid showcaseId;
        using (var scope = factory.Services.CreateScope())
            showcaseId = (await scope.ServiceProvider.GetRequiredService<IShowcase>()
                .FindAsync(company.Owner.CompanyId, default))!.CompanyId;
        var otherTools = await (await other.GetAsync("tools")).Content.ReadAsStringAsync();
        var before = await RowsAsync(showcaseId);

        // Під час показу щось змінили.
        var tools = await (await showcase.GetAsync("tools")).ReadAsync<List<ToolDto>>();
        (await showcase.PutAsJsonAsync($"tools/{tools[0].Id}/nickname",
            new { nickname = "Зайве", note = (string?)null, inGemini = false })).EnsureSuccessStatusCode();
        (await showcase.PostAsJsonAsync("brands", new { title = $"brand-{Guid.NewGuid():N}" })).EnsureSuccessStatusCode();
        (await company.Client.PostAsync("showcase/reset", null)).EnsureSuccessStatusCode();
        // Удруге поспіль — теж.
        (await company.Client.PostAsync("showcase/reset", null)).EnsureSuccessStatusCode();
        var after = await RowsAsync(showcaseId);

        foreach (var (table, count) in before)
            Assert.Equal((table, count.All - count.Own), (table, after[table].All - after[table].Own));
        Assert.Equal(before["Tool"].Own, after["Tool"].Own);
        Assert.Equal(before["ToolAssignment"].Own, after["ToolAssignment"].Own);
        Assert.Equal(before["Brand"].Own, after["Brand"].Own);
        Assert.Equal(otherTools, await (await other.GetAsync("tools")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_stale_or_foreign_presenter_is_refused_instead_of_acting_for_real()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var neighbour = await TestCompany.RegisterAsync(factory);
        var showcase = await EnterAsync(company);
        var foreignUser = (await OpenAsync(neighbour.Client)).Users[0].Id;
        var foreign = await company.LoginAsync(company.Owner.Email!);
        foreign.DefaultRequestHeaders.Add(ShowcaseAccess.Header, foreignUser.ToString());
        var (_, worker) = await company.AddUserAsync("worker");
        worker.DefaultRequestHeaders.Add(ShowcaseAccess.Header, (await OpenAsync(company.Client)).Users[0].Id.ToString());

        // Після скидання людей створено заново: старий режим закінчився.
        (await company.Client.PostAsync("showcase/reset", null)).EnsureSuccessStatusCode();

        // Працівника зупиняє ще право доступу, до самого режиму не доходить.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await worker.PostAsJsonAsync("brands", new { title = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await worker.GetAsync("tools")).StatusCode);
        foreach (var client in new[] { showcase, foreign })
        {
            var response = await client.PostAsJsonAsync("brands", new { title = $"real-{Guid.NewGuid():N}" });
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Contains("showcase_ended", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Real_accounts_and_phones_are_out_of_reach_while_presenting()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var showcase = await EnterAsync(company);
        var (_, worker) = await company.AddUserAsync("worker");

        var push = await showcase.PatchAsJsonAsync($"users/{company.Owner.Id}/fcm-token", new { fcmToken = "phone" });
        var pay = await showcase.PostAsJsonAsync("subscription/pay", new PayDto("month"));
        var byWorker = await worker.PostAsJsonAsync("showcase", new { });
        var fresh = await TestCompany.RegisterAsync(factory);
        var nothingToReset = await fresh.Client.PostAsync("showcase/reset", null);

        Assert.Equal(HttpStatusCode.Conflict, push.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, pay.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byWorker.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, nothingToReset.StatusCode);
    }

    [Fact]
    public async Task The_main_warehouse_moves_to_where_the_presenter_is()
    {
        var company = await TestCompany.RegisterAsync(factory);
        await OpenAsync(company.Client, new { latitude = 48.62, longitude = 22.29 });
        var showcase = await EnterAsync(company, "worker");

        var places = await (await showcase.GetAsync("locations")).ReadAsync<List<LocationDto>>();

        Assert.Equal((48.62, 22.29), places.Where(p => p.Name == "Головний склад")
            .Select(p => (p.Latitude, p.Longitude)).Single());
    }

    [Fact]
    public async Task Fuel_costs_come_by_month_and_match_the_approved_logs()
    {
        var showcase = await EnterAsync(await TestCompany.RegisterAsync(factory));

        var stats = await (await showcase.GetAsync("fleet-stats")).ReadAsync<VehicleFleetStatsDto>();
        var logs = await (await showcase.GetAsync("fuel-logs")).ReadAsync<List<JsonElement>>();

        Assert.Equal(6, stats.FuelByMonth.Count);
        Assert.Equal(stats.FuelCostThisMonth, stats.FuelByMonth[^1].Amount);
        Assert.Equal(logs.Where(l => l.GetProperty("status").ToString() == "Approved")
            .Sum(l => l.GetProperty("amount").GetDecimal()), stats.FuelByMonth.Sum(m => m.Amount));
    }

    [Fact]
    public async Task Overview_feed_and_covers_come_from_the_showcase_only()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var showcase = await EnterAsync(company);

        var events = await (await showcase.GetAsync("statistics/events?take=8")).ReadAsync<List<StatsEvent>>();
        var covers = new List<HttpResponseMessage>();
        foreach (var tool in events.Select(e => e.ToolId).Distinct())
            covers.Add(await showcase.GetAsync($"tool-photos/tool/{tool}/cover"));
        var foreign = await company.Client.GetAsync($"tool-photos/tool/{events[0].ToolId}/cover");
        var own = await (await company.Client.GetAsync("statistics/events")).ReadAsync<List<StatsEvent>>();

        Assert.Equal(8, events.Count);
        Assert.Equal(events.OrderByDescending(e => e.At), events);
        Assert.All(events, e => Assert.NotEmpty(e.Worker));
        Assert.Contains(covers, c => c.Content.Headers.ContentType?.MediaType == "image/jpeg");
        Assert.Equal(HttpStatusCode.NoContent, foreign.StatusCode);
        Assert.Empty(own);
    }

    [Fact]
    public async Task A_phone_syncs_the_showcase_like_any_company()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var worker = await EnterAsync(company, "worker");

        var sync = await (await worker.PostAsJsonAsync("sync", new SyncRequestDto(null, [])))
            .ReadAsync<SyncResponseDto>();

        Assert.True(sync.Changed.Tools.Count >= 25);
        Assert.Contains(sync.Changed.Assignments, a => a.ReturnedAt is null);

        // «Де інструмент»: для чужого інструмента є людина, об'єкт і термін; для позначених — код.
        var held = sync.Changed.Tools.Where(t => t.HolderId is not null).ToList();
        Assert.NotEmpty(held);
        Assert.All(held, t => Assert.Contains(sync.Changed.Locations, l => l.Id == t.TakenLocationId));
        Assert.Contains(held, t => t.DueAt is not null);
        Assert.All(sync.Changed.Tools.Where(t => t.HolderId is null),
            t => Assert.True(t.TakenLocationId is null && t.DueAt is null));
        Assert.Equal(["lost", "service", "written_off"],
            sync.Changed.Tools.Select(t => t.Mark).OfType<string>().Distinct().Order());
    }
}
