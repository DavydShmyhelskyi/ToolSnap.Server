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

    /// <summary>
    /// Клієнт розробника, що показує панель від імені людини з презентації. Розробник — із компанії
    /// <paramref name="company"/>, тож у кожного тесту своя презентація.
    /// </summary>
    public static async Task<HttpClient> EnterAsync(TestCompany company, string role = "owner")
    {
        var client = await company.DeveloperAsync();
        return Present(client, (await OpenAsync(client)).Users.First(u => u.Role == role).Id);
    }

    private static HttpClient Present(HttpClient client, Guid person)
    {
        client.DefaultRequestHeaders.Remove(ShowcaseAccess.Header);
        client.DefaultRequestHeaders.Add(ShowcaseAccess.Header, person.ToString());
        return client;
    }

    private static async Task AssertEndedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("showcase_ended", await response.Content.ReadAsStringAsync());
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
        // У справжній компанії від цього нічого не з'явилося (власник компанії і розробник).
        Assert.Equal(0, await CountAsync(company.Client, "tools"));
        Assert.Equal(2, await CountAsync(company.Client, "users"));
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
        // Скидає розробник; заголовок режиму, якого вже позбулися люди, цьому не заважає.
        (await showcase.PostAsync("showcase/reset", null)).EnsureSuccessStatusCode();
        // Удруге поспіль — теж.
        (await showcase.PostAsync("showcase/reset", null)).EnsureSuccessStatusCode();
        var after = await RowsAsync(showcaseId);

        foreach (var (table, count) in before)
            Assert.Equal((table, count.All - count.Own), (table, after[table].All - after[table].Own));
        Assert.Equal(before["Tool"].Own, after["Tool"].Own);
        Assert.Equal(before["ToolAssignment"].Own, after["ToolAssignment"].Own);
        Assert.Equal(before["Brand"].Own, after["Brand"].Own);
        Assert.Equal(otherTools, await (await other.GetAsync("tools")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Only_the_app_developer_opens_and_resets_it()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, admin) = await company.AddUserAsync("admin");
        var (_, worker) = await company.AddUserAsync("worker");
        var developer = await company.DeveloperAsync();
        // Навіть коли презентація вже є.
        var person = (await OpenAsync(developer)).Users[0].Id;

        foreach (var client in new[] { company.Client, admin, worker })
            foreach (var route in new[] { "showcase", "showcase/reset" })
            {
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(route, new { })).StatusCode);
                // Заголовок, що лишився від старої версії клієнта, прав не додає.
                Assert.Equal(HttpStatusCode.Forbidden,
                    (await Present(client, person).PostAsJsonAsync(route, new { })).StatusCode);
                client.DefaultRequestHeaders.Remove(ShowcaseAccess.Header);
            }

        Assert.Equal(HttpStatusCode.OK, (await developer.PostAsync("showcase/reset", null)).StatusCode);
        var fresh = await (await TestCompany.RegisterAsync(factory)).DeveloperAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await fresh.PostAsync("showcase/reset", null)).StatusCode);
    }

    [Fact]
    public async Task The_header_of_anyone_else_is_refused_and_nothing_is_done_for_real()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, admin) = await company.AddUserAsync("admin");
        var (_, worker) = await company.AddUserAsync("worker");
        var person = (await OpenAsync(await company.DeveloperAsync())).Users[0].Id;
        var before = await CountAsync(company.Client, "brands");

        foreach (var client in new[] { company.Client, admin, worker })
        {
            Present(client, person);
            await AssertEndedAsync(await client.GetAsync("tools"));
            await AssertEndedAsync(await client.PostAsJsonAsync("sync", new SyncRequestDto(null, [])));
        }
        foreach (var client in new[] { company.Client, admin })
            await AssertEndedAsync(await client.PostAsJsonAsync("brands", new { title = $"real-{Guid.NewGuid():N}" }));
        // Працівника зупиняє ще право доступу, до самого режиму не доходить.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await worker.PostAsJsonAsync("brands", new { title = "x" })).StatusCode);

        // Без заголовка людина працює як завжди, і зайвого у справжній компанії немає.
        company.Client.DefaultRequestHeaders.Remove(ShowcaseAccess.Header);
        Assert.Equal(before, await CountAsync(company.Client, "brands"));
    }

    [Fact]
    public async Task A_stale_or_foreign_person_is_refused()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var showcase = await EnterAsync(company);
        var foreignUser = (await OpenAsync(await (await TestCompany.RegisterAsync(factory)).DeveloperAsync())).Users[0].Id;
        var foreign = Present(await company.DeveloperAsync(), foreignUser);

        // Після скидання людей створено заново: старий режим закінчився.
        (await showcase.PostAsync("showcase/reset", null)).EnsureSuccessStatusCode();

        foreach (var client in new[] { showcase, foreign })
            await AssertEndedAsync(await client.PostAsJsonAsync("brands", new { title = $"real-{Guid.NewGuid():N}" }));
    }

    [Fact]
    public async Task Access_to_a_company_and_the_showcase_do_not_mix()
    {
        // Власник компанії дав розробнику доступ; у цій компанії теж є презентація (з попередньої версії).
        var company = await TestCompany.RegisterAsync(factory);
        ShowcaseInfo old;
        using (var scope = factory.Services.CreateScope())
            old = await scope.ServiceProvider.GetRequiredService<IShowcase>().EnsureAsync(company.Owner.CompanyId, default);
        var developer = await (await TestCompany.RegisterAsync(factory)).DeveloperAsync();
        var own = (await OpenAsync(developer)).Users[0].Id;
        var grant = await (await company.Client.PostAsJsonAsync("developer-access", new CreateDeveloperGrantDto(
            new Dictionary<string, string> { ["tools.catalog"] = "edit" }, 24))).ReadAsync<CreatedDeveloperGrantDto>();
        (await developer.PostAsJsonAsync("developer/redeem", new RedeemDeveloperCodeDto(grant.Code)))
            .EnsureSuccessStatusCode();
        developer.DefaultRequestHeaders.Add(DeveloperAccess.Header, company.Owner.CompanyId.ToString());
        Assert.Equal(HttpStatusCode.OK, (await developer.GetAsync("tools")).StatusCode);

        foreach (var person in new[] { own, old.Users[0].Id })
            await AssertEndedAsync(await Present(developer, person).GetAsync("tools"));
        developer.DefaultRequestHeaders.Remove(ShowcaseAccess.Header);
        Assert.Equal(HttpStatusCode.Forbidden, (await developer.PostAsJsonAsync("showcase", new { })).StatusCode);
    }

    [Fact]
    public async Task Leaving_brings_the_developers_own_limits_back()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var developer = await EnterAsync(company);
        var worker = await EnterAsync(company, "worker");

        // Під час показу діють права вигаданої людини, а не розробника.
        Assert.Equal(HttpStatusCode.OK, (await developer.GetAsync("tools")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await developer.GetAsync("system/detection-limit")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await developer.GetAsync("developer/requests")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await worker.GetAsync("tools")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await worker.GetAsync("statistics/company")).StatusCode);

        developer.DefaultRequestHeaders.Remove(ShowcaseAccess.Header);

        Assert.Equal(HttpStatusCode.Forbidden, (await developer.GetAsync("tools")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await developer.GetAsync("system/detection-limit")).StatusCode);
    }

    [Fact]
    public async Task Real_accounts_and_phones_are_out_of_reach_while_presenting()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var showcase = await EnterAsync(company);

        var push = await showcase.PatchAsJsonAsync($"users/{company.Owner.Id}/fcm-token", new { fcmToken = "phone" });
        var pay = await showcase.PostAsJsonAsync("subscription/pay", new PayDto("month"));

        // Код панелі дав би вигаданій людині справжню сесію.
        var approve = await showcase.PostAsync($"auth/admin-login/{Guid.NewGuid()}/approve", null);

        Assert.Equal(HttpStatusCode.Conflict, approve.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, push.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, pay.StatusCode);
    }

    [Fact]
    public async Task Demo_data_prepares_the_developers_showcase_at_start()
    {
        await using var host = factory.WithWebHostBuilder(b => b.UseSetting("Seed:DemoData", "true"));
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var developer = await db.Users.IgnoreQueryFilters().Where(u => u.Role!.Title == "appdeveloper")
            .OrderBy(u => u.CreatedAt).FirstAsync();

        Assert.NotNull(await scope.ServiceProvider.GetRequiredService<IShowcase>()
            .FindAsync(developer.CompanyId, default));
    }

    [Fact]
    public async Task The_main_warehouse_moves_to_where_the_presenter_is()
    {
        var company = await TestCompany.RegisterAsync(factory);
        await OpenAsync(await company.DeveloperAsync(), new { latitude = 48.62, longitude = 22.29 });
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
