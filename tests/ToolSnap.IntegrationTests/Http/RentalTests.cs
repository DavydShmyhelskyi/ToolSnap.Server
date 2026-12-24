using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.DTOs;
using Application.Entities.Sync;
using Domain.Models.Modules;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Оренда інструменту клієнтам: розрахунок за доби, застава, спільний парк з видачами.</summary>
[Collection(ApiCollection.Name)]
public class RentalTests(ApiFactory factory)
{
    private static readonly byte[] Pixel = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private sealed record Titled(Guid Id, string Title);

    private static async Task<Guid> IdOfAsync(HttpClient client, string route, string title) =>
        (await (await client.GetAsync(route)).ReadAsync<List<Titled>>()).Single(x => x.Title == title).Id;

    private static async Task<Guid> LocationAsync(HttpClient client) =>
        (await (await client.PostAsJsonAsync("locations", new CreateLocationDto(
                $"loc-{Guid.NewGuid():N}", await IdOfAsync(client, "location-types", "склад"), null, 50, 30)))
            .ReadAsync<LocationDto>()).Id;

    private static async Task<Guid> ToolAsync(HttpClient client) =>
        (await (await client.PostAsJsonAsync("tools", new CreateToolDto(
                await IdOfAsync(client, "tool-types", "дриль"), null, null,
                await IdOfAsync(client, "tool-statuses", "доступний"), $"sn-{Guid.NewGuid():N}"[..12], 1500m)))
            .ReadAsync<ToolDto>()).Id;

    private static async Task<SyncResponseDto> SyncAsync(HttpClient client, params SyncActionDto[] actions) =>
        await (await client.PostAsJsonAsync("sync", new SyncRequestDto(null, actions))).ReadAsync<SyncResponseDto>();

    private static SyncActionDto Action(string type, SyncActionData data, params SyncFileDto[] files) =>
        new(Guid.NewGuid(), type, DateTime.UtcNow, null, data, files);

    private static SyncFileDto Photo() => new("photo", "state.png", "image/png", Convert.ToBase64String(Pixel));

    private async Task<(TestCompany Company, HttpClient Worker, Guid Location, Guid Renter)> SetupAsync()
    {
        var company = await TestCompany.RegisterAsync(factory);
        await company.Client.PutAsJsonAsync($"modules/{ModuleNames.ToolRental}", new SetCompanyModuleDto(true));
        var (_, worker) = await company.AddUserAsync("worker");
        var renter = await (await company.Client.PostAsJsonAsync("renters",
            new CreateRenterDto("ТОВ «Будмайстер»", "+380671112233", "ЄДРПОУ 12345678"))).ReadAsync<RenterDto>();
        return (company, worker, await LocationAsync(company.Client), renter.Id);
    }

    private static Task<HttpResponseMessage> RentAsync(HttpClient client, Guid renter, Guid tool,
        DateTime? startsAt = null, decimal deposit = 0, decimal prepayment = 0) =>
        client.PostAsJsonAsync("rentals", new CreateRentalDto(renter, startsAt, DateTime.UtcNow.AddDays(1),
            deposit, prepayment, null, [new CreateRentalItemDto(tool, 150m)]));

    [Fact]
    public async Task Two_clicks_on_close_make_one_final_payment()
    {
        var (company, _, _, renter) = await SetupAsync();
        var created = await (await RentAsync(company.Client, renter, await ToolAsync(company.Client),
            DateTime.UtcNow.AddHours(-1))).ReadAsync<RentalDto>();
        var item = created.Items.Single().Id;
        (await company.Client.PostAsJsonAsync($"rentals/{created.Id}/items/{item}/return",
            new ReturnRentalItemDto(false, null))).EnsureSuccessStatusCode();
        Task<HttpResponseMessage> CloseAsync() => company.Client.PostAsJsonAsync(
            $"rentals/{created.Id}/close", new CloseRentalDto(150m, 0, null));

        var answers = await Task.WhenAll(CloseAsync(), CloseAsync());

        Assert.Single(answers, a => a.IsSuccessStatusCode);
        var rental = await (await company.Client.GetAsync($"rentals/{created.Id}")).ReadAsync<RentalDto>();
        Assert.Equal(0m, rental.Balance);
        Assert.Single(rental.Payments, p => p.Kind == "final");
    }

    [Fact]
    public async Task A_tool_is_never_issued_and_rented_at_once()
    {
        var (company, worker, location, renter) = await SetupAsync();
        for (var i = 0; i < 6; i++)
        {
            var tool = await ToolAsync(company.Client);

            var take = SyncAsync(worker, Action(SyncActionTypes.ToolTake,
                new SyncActionData { ToolId = tool, LocationId = location }, Photo()));
            var rent = RentAsync(company.Client, renter, tool);
            await Task.WhenAll(take, rent);

            Assert.NotEqual((await take).Results.Single().Status == "applied", (await rent).IsSuccessStatusCode);
        }
    }

    [Fact]
    public async Task A_prepayment_counts_when_it_is_paid()
    {
        var (company, _, _, renter) = await SetupAsync();
        (await company.Client.PostAsJsonAsync("rentals", new CreateRentalDto(renter, DateTime.UtcNow.AddDays(40),
            DateTime.UtcNow.AddDays(45), 500m, 777m, null,
            [new CreateRentalItemDto(await ToolAsync(company.Client), 150m)]))).EnsureSuccessStatusCode();

        var stats = await (await company.Client.GetAsync("statistics/rentals")).ReadAsync<RentalStatsDto>();

        Assert.Equal(777m, stats.Received);
    }

    [Fact]
    public async Task A_rental_is_charged_by_actual_days_and_the_deposit_is_settled()
    {
        var (company, worker, location, renter) = await SetupAsync();
        var tool = await ToolAsync(company.Client);

        var created = await (await RentAsync(company.Client, renter, tool,
            DateTime.UtcNow.AddDays(-3).AddHours(-1), deposit: 1000m, prepayment: 200m)).ReadAsync<RentalDto>();
        var item = Assert.Single(created.Items);
        Assert.Equal("open", created.Status);
        Assert.Equal(4, item.Days);
        Assert.Equal(600m, created.Charge);
        Assert.Equal(400m, created.Balance);
        Assert.Equal(1000m, created.DepositHeld);

        // Здане в оренду працівнику не видається, а вдруге не здається.
        var take = await SyncAsync(worker, Action(SyncActionTypes.ToolTake,
            new SyncActionData { ToolId = tool, LocationId = location }, Photo()));
        Assert.Equal("Інструмент в оренді в клієнта.", take.Results.Single().Error);
        Assert.Equal(HttpStatusCode.BadRequest, (await RentAsync(company.Client, renter, tool)).StatusCode);

        // Адміністрація видає й приймає з телефона, з фото.
        var phone = await SyncAsync(company.Client, Action(SyncActionTypes.RentalHandover,
            new SyncActionData { RentalItemId = item.Id }, Photo()));
        Assert.Equal("applied", phone.Results.Single().Status);
        var seen = Assert.Single(phone.Changed.Rentals, r => r.Id == created.Id);
        Assert.True(seen.Items.Single().HasHandoverPhoto);

        Assert.Equal(HttpStatusCode.BadRequest, (await company.Client.PostAsJsonAsync($"rentals/{created.Id}/close",
            new CloseRentalDto(400m, 800m, null))).StatusCode);
        // Інструмент у клієнта: скасування «звільнило» б його лише на папері.
        Assert.Equal(HttpStatusCode.BadRequest,
            (await company.Client.PostAsync($"rentals/{created.Id}/cancel", null)).StatusCode);

        var noNote = await SyncAsync(company.Client, Action(SyncActionTypes.RentalReturn,
            new SyncActionData { RentalItemId = item.Id, Damaged = true }));
        Assert.Equal("Опишіть пошкодження.", noNote.Results.Single().Error);
        var returned = await SyncAsync(company.Client, Action(SyncActionTypes.RentalReturn,
            new SyncActionData { RentalItemId = item.Id, Damaged = true, DamageNote = "Тріснув корпус" }, Photo()));
        Assert.Equal("applied", returned.Results.Single().Status);
        // Закрита позиція зникає з телефона разом з орендою, коли та закриється.

        Assert.Equal(HttpStatusCode.OK,
            (await company.Client.GetAsync($"rentals/{created.Id}/items/{item.Id}/photos/return")).StatusCode);

        var tooMuch = await company.Client.PostAsJsonAsync($"rentals/{created.Id}/close",
            new CloseRentalDto(400m, 1200m, null));
        Assert.Equal(HttpStatusCode.BadRequest, tooMuch.StatusCode);

        // Частину застави утримано через пошкодження.
        var closed = await (await company.Client.PostAsJsonAsync($"rentals/{created.Id}/close",
            new CloseRentalDto(400m, 800m, "Утримано 200 грн за корпус"))).ReadAsync<RentalDto>();
        Assert.Equal("closed", closed.Status);
        Assert.Equal(0m, closed.Balance);
        Assert.Equal(200m, closed.DepositHeld);
        Assert.True(closed.Items.Single().IsDamaged);

        var after = await SyncAsync(worker);
        Assert.DoesNotContain(after.Changed.Rentals, r => r.Id == created.Id);

        var stats = await (await company.Client.GetAsync("statistics/rentals")).ReadAsync<RentalStatsDto>();
        Assert.Equal(600m, stats.Income);
        Assert.Equal(600m, stats.Received);
        Assert.Equal(tool, Assert.Single(stats.Tools).ToolId);

        // Після повернення інструмент знову можна здати.
        Assert.Equal(HttpStatusCode.Created, (await RentAsync(company.Client, renter, tool)).StatusCode);
    }

    [Fact]
    public async Task A_deposit_is_not_overpaid_and_a_handover_is_not_repeated()
    {
        var (company, _, _, renter) = await SetupAsync();
        var rental = await (await RentAsync(company.Client, renter, await ToolAsync(company.Client), deposit: 100))
            .ReadAsync<RentalDto>();
        var item = rental.Items.Single().Id;
        Task<HttpResponseMessage> PayAsync(decimal amount) => company.Client.PostAsJsonAsync($"rentals/{rental.Id}/payments",
            new AddRentalPaymentDto(amount, "deposit_out", null));

        Assert.Equal(HttpStatusCode.BadRequest, (await PayAsync(100.01m)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PayAsync(40)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PayAsync(61)).StatusCode);

        Task<HttpResponseMessage> HandOverAsync() => company.Client.PostAsync($"rentals/{rental.Id}/items/{item}/handover", null);
        Assert.Equal(HttpStatusCode.OK, (await HandOverAsync()).StatusCode);
        var again = await HandOverAsync();
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Contains("rental_item_handed_over", await again.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_late_handover_from_the_phone_does_not_reject_the_return_that_follows()
    {
        var (company, _, _, renter) = await SetupAsync();
        var rental = await (await RentAsync(company.Client, renter, await ToolAsync(company.Client))).ReadAsync<RentalDto>();
        var data = new SyncActionData { RentalItemId = rental.Items.Single().Id };
        async Task<RentalItemDto> ItemAsync() => (await (await company.Client.GetAsync($"rentals/{rental.Id}"))
            .ReadAsync<RentalDto>()).Items.Single();
        (await company.Client.PostAsync($"rentals/{rental.Id}/items/{data.RentalItemId}/handover", null)).EnsureSuccessStatusCode();
        var first = (await ItemAsync()).HandedOverAt;

        var handover = Action(SyncActionTypes.RentalHandover, data, Photo());
        var answer = await SyncAsync(company.Client, handover,
            Action(SyncActionTypes.RentalReturn, data, Photo()) with { DependsOn = handover.Id });

        Assert.All(answer.Results, r => Assert.Equal("applied", r.Status));
        var item = await ItemAsync();
        Assert.Equal((first, true), (item.HandedOverAt, item.HasHandoverPhoto));
        Assert.NotNull(item.ReturnedAt);
    }

    [Fact]
    public async Task Only_the_administration_hands_over_and_takes_back()
    {
        var (company, worker, _, renter) = await SetupAsync();
        var (_, admin) = await company.AddUserAsync("admin");
        var tool = await ToolAsync(company.Client);
        var rental = await (await RentAsync(company.Client, renter, tool)).ReadAsync<RentalDto>();
        var data = new SyncActionData { RentalItemId = rental.Items.Single().Id };
        async Task<RentalItemDto> ItemAsync() => (await (await company.Client.GetAsync($"rentals/{rental.Id}"))
            .ReadAsync<RentalDto>()).Items.Single();
        async Task RefusedAsync(string type)
        {
            var answer = (await SyncAsync(worker, Action(type, data, Photo()))).Results.Single();
            Assert.Equal(("rejected", "sync_rental_admin_only"), (answer.Status, answer.Code));
            Assert.Contains("лише власник компанії чи адміністратор", answer.Error);
        }

        await RefusedAsync(SyncActionTypes.RentalHandover);
        var untouched = await ItemAsync();
        Assert.Null(untouched.HandedOverAt);
        Assert.False(untouched.HasHandoverPhoto);

        var handed = await SyncAsync(admin, Action(SyncActionTypes.RentalHandover, data, Photo()));
        Assert.Equal("applied", handed.Results.Single().Status);
        Assert.NotNull((await ItemAsync()).HandedOverAt);

        await RefusedAsync(SyncActionTypes.RentalReturn);
        Assert.Null((await ItemAsync()).ReturnedAt);

        var returned = await SyncAsync(admin, Action(SyncActionTypes.RentalReturn, data, Photo()));
        Assert.Equal("applied", returned.Results.Single().Status);
        Assert.NotNull((await ItemAsync()).ReturnedAt);
    }

    [Fact]
    public async Task A_workers_phone_knows_the_tool_is_rented_but_not_to_whom_or_for_how_much()
    {
        var (company, worker, _, renter) = await SetupAsync();
        var (_, admin) = await company.AddUserAsync("admin");
        var tool = await ToolAsync(company.Client);
        var rental = await (await company.Client.PostAsJsonAsync("rentals", new CreateRentalDto(renter, null,
            DateTime.UtcNow.AddDays(1), 1234.5m, 321.25m, "Дзвонити після шостої",
            [new CreateRentalItemDto(tool, 157.75m)]))).ReadAsync<RentalDto>();
        await SyncAsync(admin, Action(SyncActionTypes.RentalHandover,
            new SyncActionData { RentalItemId = rental.Items.Single().Id }));

        async Task<JsonElement> RentalAsync(HttpClient client)
        {
            var response = await client.PostAsJsonAsync("sync", new SyncRequestDto(null, []));
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("changed").GetProperty("rentals").EnumerateArray()
                .Single(r => r.GetProperty("id").GetGuid() == rental.Id).Clone();
        }
        // Поле, якого працівник не має бачити, приходить порожнім: перелічуємо заповнені.
        static string[] Filled(JsonElement json) => json.EnumerateObject()
            .Where(p => p.Value.ValueKind != JsonValueKind.Null).Select(p => p.Name).Order().ToArray();

        var seen = await RentalAsync(worker);
        Assert.Equal(["dueAt", "id", "isOverdue", "items"], Filled(seen));
        var item = seen.GetProperty("items").EnumerateArray().Single();
        // Позицію ще не повернули, тож returnedAt порожнє.
        Assert.Equal(["handedOverAt", "id", "toolId"], Filled(item));
        Assert.Equal(tool, item.GetProperty("toolId").GetGuid());
        Assert.Equal(rental.DueAt, seen.GetProperty("dueAt").GetDateTime(), TimeSpan.FromSeconds(1));
        foreach (var secret in new[] { "Будмайстер", "1234.5", "321.25", "157.75", "шостої" })
            Assert.DoesNotContain(secret, seen.GetRawText());

        foreach (var client in new[] { company.Client, admin })
        {
            var full = await RentalAsync(client);
            Assert.Equal("ТОВ «Будмайстер»", full.GetProperty("renterName").GetString());
            Assert.Equal(1234.5m, full.GetProperty("deposit").GetDecimal());
            Assert.Equal("Дзвонити після шостої", full.GetProperty("note").GetString());
            Assert.NotEmpty(full.GetProperty("payments").EnumerateArray());
            Assert.Equal(157.75m, full.GetProperty("items")[0].GetProperty("dailyPrice").GetDecimal());
            // Телефон клієнта — лише в панелі.
            Assert.DoesNotContain("380671112233", full.GetRawText());
        }
    }

    [Fact]
    public async Task A_tool_on_a_workers_hands_cannot_be_rented_and_a_cancelled_rental_frees_the_tool()
    {
        var (company, worker, location, renter) = await SetupAsync();
        var held = await ToolAsync(company.Client);
        var taken = await SyncAsync(worker, Action(SyncActionTypes.ToolTake,
            new SyncActionData { ToolId = held, LocationId = location }, Photo()));
        Assert.Equal("applied", taken.Results.Single().Status);

        var refused = await RentAsync(company.Client, renter, held);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("на руках у працівника", await refused.Content.ReadAsStringAsync());

        var free = await ToolAsync(company.Client);
        var rental = await (await RentAsync(company.Client, renter, free)).ReadAsync<RentalDto>();
        var cancelled = await (await company.Client.PostAsync($"rentals/{rental.Id}/cancel", null))
            .ReadAsync<RentalDto>();
        Assert.Equal("cancelled", cancelled.Status);
        Assert.Equal(0m, cancelled.Balance);
        var takeFree = await SyncAsync(worker, Action(SyncActionTypes.ToolTake,
            new SyncActionData { ToolId = free, LocationId = location }, Photo()));
        Assert.Equal("applied", takeFree.Results.Single().Status);
    }

    [Fact]
    public async Task Renter_contacts_are_encrypted_and_other_companies_see_nothing()
    {
        var (company, worker, _, renter) = await SetupAsync();
        var tool = await ToolAsync(company.Client);
        var rental = await (await RentAsync(company.Client, renter, tool)).ReadAsync<RentalDto>();
        Assert.Equal("+380671112233", rental.RenterPhone);

        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var stored = await context.Database
                .SqlQuery<string>($"select phone as \"Value\" from renters where id = {renter}")
                .SingleAsync();
            Assert.DoesNotContain("380671112233", stored);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await worker.GetAsync("rentals")).StatusCode);

        var other = await TestCompany.RegisterAsync(factory);
        await other.Client.PutAsJsonAsync($"modules/{ModuleNames.ToolRental}", new SetCompanyModuleDto(true));
        var item = rental.Items.Single().Id;
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.GetAsync($"rentals/{rental.Id}")).StatusCode);
        Assert.Empty(await (await other.Client.GetAsync("renters")).ReadAsync<List<RenterDto>>());
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.PostAsync(
            $"rentals/{rental.Id}/items/{item}/handover", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.PostAsJsonAsync(
            $"rentals/{rental.Id}/items/{item}/return", new ReturnRentalItemDto(false, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.PostAsJsonAsync(
            $"rentals/{rental.Id}/close", new CloseRentalDto(0, 0, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.PostAsync($"rentals/{rental.Id}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.PostAsJsonAsync(
            $"rentals/{rental.Id}/payments", new AddRentalPaymentDto(10, "final", null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.GetAsync(
            $"rentals/{rental.Id}/items/{item}/photos/handover")).StatusCode);
        // Чужий інструмент у своїй оренді — теж ні.
        var foreignRenter = await (await other.Client.PostAsJsonAsync("renters", new CreateRenterDto("Клієнт", null, null)))
            .ReadAsync<RenterDto>();
        Assert.Equal(HttpStatusCode.NotFound, (await RentAsync(other.Client, foreignRenter.Id, tool)).StatusCode);
    }
}
