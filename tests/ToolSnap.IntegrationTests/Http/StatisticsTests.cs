using System.Net;
using System.Net.Http.Json;
using Api.DTOs;
using Application.Entities.Sync;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Статистика по компанії, об'єктах і працівниках: рахується на сервері.</summary>
[Collection(ApiCollection.Name)]
public class StatisticsTests(ApiFactory factory)
{
    private sealed record Titled(Guid Id, string Title);

    private static async Task<Guid> IdOfAsync(HttpClient client, string route, string title) =>
        (await (await client.GetAsync(route)).ReadAsync<List<Titled>>()).Single(x => x.Title == title).Id;

    private static async Task<Guid> NewToolAsync(HttpClient client) =>
        (await (await client.PostAsJsonAsync("tools", new CreateToolDto(
                await IdOfAsync(client, "tool-types", "дриль"), null, null,
                await IdOfAsync(client, "tool-statuses", "доступний"), $"sn-{Guid.NewGuid():N}"[..12], 1500m)))
            .ReadAsync<ToolDto>()).Id;

    private static async Task<Guid> NewLocationAsync(HttpClient client, string name) =>
        (await (await client.PostAsJsonAsync("locations", new CreateLocationDto(
            name, await IdOfAsync(client, "location-types", "склад"), null, 50, 30))).ReadAsync<LocationDto>()).Id;

    private static async Task SendAsync(HttpClient client, string type, Guid tool, Guid location, DateTime at)
    {
        var action = new SyncActionDto(Guid.NewGuid(), type, at, null,
            new SyncActionData { ToolId = tool, LocationId = location },
            [new SyncFileDto("photo", "p.png", "image/png",
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==")]);
        var response = await (await client.PostAsJsonAsync("sync", new SyncRequestDto(null, [action])))
            .ReadAsync<SyncResponseDto>();
        Assert.Equal("applied", response.Results.Single().Status);
    }

    [Fact]
    public async Task Numbers_are_counted_per_company_location_and_worker()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var north = await NewLocationAsync(client, $"north-{Guid.NewGuid():N}");
        var south = await NewLocationAsync(client, $"south-{Guid.NewGuid():N}");
        var returned = await NewToolAsync(client);
        var kept = await NewToolAsync(client);

        // Перший інструмент узято на півночі 3 години тому й повернуто на півдні; другий лишився на руках.
        await SendAsync(client, SyncActionTypes.ToolTake, returned, north, DateTime.UtcNow.AddHours(-3));
        await SendAsync(client, SyncActionTypes.ToolReturn, returned, south, DateTime.UtcNow);
        await SendAsync(client, SyncActionTypes.ToolTake, kept, north, DateTime.UtcNow);

        var stats = await (await client.GetAsync("statistics/company")).ReadAsync<CompanyStatsDto>();
        Assert.Equal(2, stats.ToolsTotal);
        Assert.Equal(2, stats.Takes);
        Assert.Equal(1, stats.Returns);
        Assert.Equal(1, stats.OnHands);
        Assert.Equal(0, stats.Overdue);
        Assert.Equal(1, stats.ActiveWorkers);
        Assert.Equal(3.0, stats.AverageHoldHours!.Value, 0.2);
        Assert.Equal(0, stats.DebtCount);
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow), stats.PerDay[^1].Day);
        Assert.Equal(2, stats.PerDay.Sum(d => d.Takes));

        var locations = await (await client.GetAsync("statistics/locations")).ReadAsync<List<LocationStatsDto>>();
        var northStats = locations.Single(l => l.LocationId == north);
        var southStats = locations.Single(l => l.LocationId == south);
        Assert.Equal((2, 0, 1), (northStats.Takes, northStats.Returns, northStats.OnHands));
        Assert.Equal((0, 1, 0), (southStats.Takes, southStats.Returns, southStats.OnHands));

        var workers = await (await client.GetAsync("statistics/workers")).ReadAsync<List<WorkerStatsDto>>();
        var owner = Assert.Single(workers);
        Assert.Equal(company.Owner.Id, owner.UserId);
        Assert.Equal((2, 1, 1), (owner.Takes, owner.Returns, owner.OnHands));

        var card = await (await client.GetAsync($"statistics/workers/{company.Owner.Id}")).ReadAsync<WorkerCardDto>();
        Assert.Equal(2, card.PerDay.Sum(d => d.Takes));
    }

    [Fact]
    public async Task The_period_limits_what_is_counted_and_bad_periods_are_rejected()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var site = await NewLocationAsync(client, $"site-{Guid.NewGuid():N}");
        await SendAsync(client, SyncActionTypes.ToolTake, await NewToolAsync(client), site, DateTime.UtcNow);

        var old = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-200);
        var past = await (await client.GetAsync($"statistics/company?from={old:yyyy-MM-dd}&to={old.AddDays(10):yyyy-MM-dd}"))
            .ReadAsync<CompanyStatsDto>();

        Assert.Equal(0, past.Takes);
        // Те, що на руках зараз, не залежить від періоду.
        Assert.Equal(1, past.OnHands);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync("statistics/company?from=2026-02-01&to=2026-01-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync("statistics/company?from=2020-01-01&to=2026-01-01")).StatusCode);
    }

    [Fact]
    public async Task Another_company_and_ordinary_workers_do_not_see_the_numbers()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var other = await TestCompany.RegisterAsync(factory);
        var site = await NewLocationAsync(company.Client, $"site-{Guid.NewGuid():N}");
        await SendAsync(company.Client, SyncActionTypes.ToolTake, await NewToolAsync(company.Client), site,
            DateTime.UtcNow);
        var (_, worker) = await company.AddUserAsync("worker");

        var foreign = await (await other.Client.GetAsync("statistics/company")).ReadAsync<CompanyStatsDto>();
        var foreignLocations = await (await other.Client.GetAsync("statistics/locations"))
            .ReadAsync<List<LocationStatsDto>>();
        var foreignWorkers = await (await other.Client.GetAsync("statistics/workers"))
            .ReadAsync<List<WorkerStatsDto>>();

        Assert.Equal((0, 0, 0), (foreign.ToolsTotal, foreign.Takes, foreign.OnHands));
        Assert.Empty(foreignLocations);
        Assert.Equal(other.Owner.Id, Assert.Single(foreignWorkers).UserId);
        Assert.Equal(HttpStatusCode.NotFound,
            (await other.Client.GetAsync($"statistics/workers/{company.Owner.Id}")).StatusCode);

        foreach (var route in new[] { "company", "locations", "workers", $"workers/{company.Owner.Id}" })
            Assert.Equal(HttpStatusCode.Forbidden, (await worker.GetAsync($"statistics/{route}")).StatusCode);
    }

    [Fact]
    public async Task Every_tool_is_counted_in_exactly_one_state()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var location = await NewLocationAsync(client, $"states-{Guid.NewGuid():N}");

        async Task<Guid> WithStatus(string title) =>
            (await (await client.PostAsJsonAsync("tools", new CreateToolDto(
                    await IdOfAsync(client, "tool-types", "дриль"), null, null,
                    await IdOfAsync(client, "tool-statuses", title), $"sn-{Guid.NewGuid():N}"[..12], 1500m)))
                .ReadAsync<ToolDto>()).Id;

        await WithStatus("доступний");
        await SendAsync(client, SyncActionTypes.ToolTake, await WithStatus("доступний"), location, DateTime.UtcNow);
        await WithStatus("на обслуговуванні");
        await WithStatus("втрачений");
        await WithStatus("списаний");

        // Виданий, а потім утрачений: важливіша позначка адміністратора.
        var lost = await WithStatus("доступний");
        await SendAsync(client, SyncActionTypes.ToolTake, lost, location, DateTime.UtcNow);
        await client.PatchAsJsonAsync($"tools/{lost}/change-status",
            new { toolStatusId = await IdOfAsync(client, "tool-statuses", "втрачений") });

        var stats = await (await client.GetAsync("statistics/company")).ReadAsync<CompanyStatsDto>();

        Assert.Equal(6, stats.ToolsTotal);
        Assert.Equal((1, 1, 0, 1, 2, 1), (stats.States.Free, stats.States.OnHands, stats.States.Rented,
            stats.States.Service, stats.States.Lost, stats.States.WrittenOff));
    }

    [Fact]
    public async Task In_use_is_never_stored_by_hand()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var inUse = await IdOfAsync(client, "tool-statuses", "використовується");
        var available = await IdOfAsync(client, "tool-statuses", "доступний");

        var tool = await (await client.PostAsJsonAsync("tools", new CreateToolDto(
                await IdOfAsync(client, "tool-types", "дриль"), null, null, inUse,
                $"sn-{Guid.NewGuid():N}"[..12], 1500m))).ReadAsync<ToolDto>();
        var changed = await (await client.PatchAsJsonAsync($"tools/{tool.Id}/change-status", new { toolStatusId = inUse }))
            .ReadAsync<ToolDto>();

        Assert.Equal(available, tool.ToolStatusId);
        Assert.Equal(available, changed.ToolStatusId);
    }
}
