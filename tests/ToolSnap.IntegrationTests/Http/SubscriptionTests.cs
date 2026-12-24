using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.DTOs;
using Application.Entities.Sync;
using Domain.Models.Subscriptions;
using Infrastructure.BackgroundJobs;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Підписка: демо до оплати, додатковий місяць, обмеження після нього.</summary>
[Collection(ApiCollection.Name)]
public class SubscriptionTests(ApiFactory factory)
{
    private sealed record Titled(Guid Id, string Title);

    private WebApplicationFactory<Program> Enforcing(bool stubPayments = false, string? panelUrl = null) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Subscription:Enforce", "true");
            builder.UseSetting("Subscription:AllowStubPayments", stubPayments ? "true" : "false");
            builder.UseSetting("Subscription:AdminPanelUrl", panelUrl ?? "");
        });

    private static async Task<(HttpClient Client, AuthenticationResponseDto Owner)> NewOwnerAsync(
        WebApplicationFactory<Program> host)
    {
        var id = Guid.NewGuid().ToString("N");
        var owner = await (await host.CreateClient().PostAsJsonAsync("auth/register",
                new RegisterDto($"Owner {id}", $"owner-{id}@itest.local", TestCompany.Password, $"co-{id}")))
            .ReadAsync<AuthenticationResponseDto>();
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", owner.AccessToken);
        return (client, owner);
    }

    private static async Task SetActiveUntilAsync(WebApplicationFactory<Program> host, Guid companyId, DateTime? until)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.Subscriptions.RemoveRange(
            await context.Subscriptions.IgnoreQueryFilters().Where(s => s.CompanyId == companyId).ToListAsync());
        if (until is { } value)
            context.Subscriptions.Add(Subscription.New(companyId, value));
        await context.SaveChangesAsync();
    }

    private static async Task<SubscriptionDto> StatusAsync(HttpClient client) =>
        await (await client.GetAsync("subscription")).ReadAsync<SubscriptionDto>();

    private static async Task<Guid> IdOfAsync(HttpClient client, string route, string title) =>
        (await (await client.GetAsync(route)).ReadAsync<List<Titled>>()).Single(x => x.Title == title).Id;

    [Fact]
    public async Task A_new_company_has_only_the_demo_until_it_pays()
    {
        await using var host = Enforcing();
        var (client, owner) = await NewOwnerAsync(host);

        var status = await StatusAsync(client);
        var tools = await client.GetAsync("tools");
        var worker = await client.PostAsJsonAsync("users", new CreateUserDto(
            "Працівник", Username(), Guid.NewGuid()));
        var admin = await host.CreateClient().PostAsJsonAsync("auth/login",
            new global::Api.DTOs.LoginDto(owner.Email, TestCompany.Password, "admin"));
        var sync = await client.PostAsJsonAsync("sync", new SyncRequestDto());

        Assert.Equal("demo", status.State);
        Assert.Null(status.ActiveUntil);
        Assert.Equal(["month", "quarter", "year"], status.Plans.Select(p => p.Period));
        Assert.Equal(HttpStatusCode.PaymentRequired, tools.StatusCode);
        Assert.Equal(HttpStatusCode.PaymentRequired, worker.StatusCode);
        Assert.Equal(HttpStatusCode.PaymentRequired, admin.StatusCode);
        Assert.Equal(HttpStatusCode.PaymentRequired, sync.StatusCode);
        // Вхід із телефона й власний профіль працюють.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("auth/profile")).StatusCode);
    }

    [Fact]
    public async Task The_stub_payment_is_off_outside_development_unless_allowed()
    {
        await using var closed = Enforcing();
        var (client, _) = await NewOwnerAsync(closed);

        var refused = await client.PostAsJsonAsync("subscription/pay", new PayDto("month"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
        Assert.Equal("demo", (await StatusAsync(client)).State);
    }

    [Fact]
    public async Task Paying_opens_the_company_and_shows_the_panel_address()
    {
        await using var host = Enforcing(stubPayments: true, panelUrl: "https://admin.example.test");
        var (client, owner) = await NewOwnerAsync(host);

        var before = DateTime.UtcNow;
        var paid = await (await client.PostAsJsonAsync("subscription/pay", new PayDto("quarter")))
            .ReadAsync<SubscriptionDto>();

        Assert.Equal("active", paid.State);
        Assert.Equal(before.AddMonths(3), paid.ActiveUntil!.Value, TimeSpan.FromMinutes(1));
        Assert.Equal("https://admin.example.test", paid.AdminPanelUrl);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("tools")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.CreateClient().PostAsJsonAsync("auth/login",
            new global::Api.DTOs.LoginDto(owner.Email, TestCompany.Password, "admin"))).StatusCode);

        // Дострокова оплата продовжує період, а не обнуляє його.
        var extended = await (await client.PostAsJsonAsync("subscription/pay", new PayDto("month")))
            .ReadAsync<SubscriptionDto>();
        Assert.Equal(paid.ActiveUntil.Value.AddMonths(1), extended.ActiveUntil!.Value, TimeSpan.FromSeconds(5));

        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("subscription/pay", new PayDto("decade"))).StatusCode);
    }

    [Fact]
    public async Task Only_the_owner_pays_and_each_company_has_its_own_status()
    {
        await using var host = Enforcing(stubPayments: true);
        var (client, owner) = await NewOwnerAsync(host);
        var (other, _) = await NewOwnerAsync(host);
        await client.PostAsJsonAsync("subscription/pay", new PayDto("year"));
        await SetActiveUntilAsync(host, owner.CompanyId, DateTime.UtcNow.AddYears(1));

        var role = await IdOfAsync(client, "roles", "worker");
        var created = await (await client.PostAsJsonAsync("users", new CreateUserDto("Пет", Username(), role)))
            .ReadAsync<UserDto>();
        var worker = host.CreateClient();
        worker.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            (await (await host.CreateClient().PostAsJsonAsync("auth/login",
                new global::Api.DTOs.LoginDto(created.Username, created.TemporaryPassword!))).ReadAsync<AuthenticationResponseDto>())
            .AccessToken);
        await worker.PatchAsJsonAsync($"users/{created.Id}/change-password",
            new ChangePasswordDto(created.TemporaryPassword!, "Own-password-1"));

        Assert.Equal(HttpStatusCode.Forbidden,
            (await worker.PostAsJsonAsync("subscription/pay", new PayDto("month"))).StatusCode);
        Assert.Equal("active", (await StatusAsync(worker)).State);
        Assert.Equal("demo", (await StatusAsync(other)).State);
    }

    [Fact]
    public async Task An_extra_month_keeps_everything_and_then_access_is_restricted_without_losing_data()
    {
        await using var host = Enforcing(stubPayments: true);
        var (client, owner) = await NewOwnerAsync(host);
        var location = (await (await client.PostAsJsonAsync("subscription/pay", new PayDto("month")))
            .ReadAsync<SubscriptionDto>()).State;
        Assert.Equal("active", location);

        var site = await client.PostAsJsonAsync("locations", new CreateLocationDto(
            "Склад", await IdOfAsync(client, "location-types", "склад"), null, 50, 30));
        var locationId = (await site.ReadAsync<LocationDto>()).Id;
        var tool = (await (await client.PostAsJsonAsync("tools", new CreateToolDto(
                await IdOfAsync(client, "tool-types", "дриль"), null, null,
                await IdOfAsync(client, "tool-statuses", "доступний"), "SUB-1", 100m)))
            .ReadAsync<ToolDto>()).Id;

        var second = await NewToolAsync(client);

        // Період закінчився 10 днів тому: додатковий місяць, усе працює.
        await SetActiveUntilAsync(host, owner.CompanyId, DateTime.UtcNow.AddDays(-10));
        Assert.Equal("grace", (await StatusAsync(client)).State);
        var grace = await client.PostAsJsonAsync("sync", new SyncRequestDto(null, [
            Action(SyncActionTypes.ToolTake, new SyncActionData { ToolId = tool, LocationId = locationId })]));
        Assert.Equal("applied", (await grace.ReadAsync<SyncResponseDto>()).Results.Single().Status);

        // 40 днів тому: додатковий місяць минув.
        await SetActiveUntilAsync(host, owner.CompanyId, DateTime.UtcNow.AddDays(-40));
        var restricted = await StatusAsync(client);
        Assert.Equal("restricted", restricted.State);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("tools")).StatusCode);
        Assert.Equal(HttpStatusCode.PaymentRequired, (await client.PostAsJsonAsync("tools", new CreateToolDto(
            await IdOfAsync(client, "tool-types", "дриль"), null, null,
            await IdOfAsync(client, "tool-statuses", "доступний"), "SUB-2", 1m))).StatusCode);
        Assert.Equal(HttpStatusCode.PaymentRequired, (await client.PostAsJsonAsync("users", new CreateUserDto(
            "Новий", Username(), await IdOfAsync(client, "roles", "worker")))).StatusCode);

        // Повернення проходить, нова видача — ні, дані на місці.
        var response = await (await client.PostAsJsonAsync("sync", new SyncRequestDto(null, [
            Action(SyncActionTypes.ToolReturn, new SyncActionData { ToolId = tool, LocationId = locationId }),
            Action(SyncActionTypes.ToolTake, new SyncActionData { ToolId = second, LocationId = locationId })])))
            .ReadAsync<SyncResponseDto>();
        Assert.Equal(["applied", "rejected"], response.Results.Select(r => r.Status));
        Assert.Contains("Підписка закінчилась", response.Results[1].Error);
        Assert.Equal(2, response.Changed.Tools.Count(t => t.Id == tool || t.Id == second));
        Assert.Equal("restricted", response.Subscription!.State);

        // Оплата повертає все; відлік іде від дати оплати.
        var repaid = await (await client.PostAsJsonAsync("subscription/pay", new PayDto("month")))
            .ReadAsync<SubscriptionDto>();
        Assert.Equal("active", repaid.State);
        Assert.Equal(DateTime.UtcNow.AddMonths(1), repaid.ActiveUntil!.Value, TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("tools", new CreateToolDto(
            await IdOfAsync(client, "tool-types", "дриль"), null, null,
            await IdOfAsync(client, "tool-statuses", "доступний"), "SUB-3", 1m))).StatusCode);
    }

    [Fact]
    public async Task Two_payments_at_once_extend_twice()
    {
        await using var host = Enforcing(stubPayments: true);
        var (client, _) = await NewOwnerAsync(host);
        (await client.PostAsJsonAsync("subscription/pay", new PayDto("month"))).EnsureSuccessStatusCode();
        var before = (await StatusAsync(client)).ActiveUntil!.Value;

        var answers = await Task.WhenAll(client.PostAsJsonAsync("subscription/pay", new PayDto("month")),
            client.PostAsJsonAsync("subscription/pay", new PayDto("month")));

        Assert.All(answers, a => a.EnsureSuccessStatusCode());
        Assert.Equal(before.AddMonths(1).AddMonths(1), (await StatusAsync(client)).ActiveUntil!.Value,
            TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task After_the_restriction_a_new_shift_by_hand_and_the_edit_policy_need_payment()
    {
        await using var host = Enforcing();
        var (client, owner) = await NewOwnerAsync(host);
        var shift = new { startedAt = DateTime.UtcNow.AddHours(-3), endedAt = DateTime.UtcNow.AddHours(-1), reason = "x" };
        var policy = new { maxDays = 3, closeWorkingDay = 2, closeHour = 12 };
        await SetActiveUntilAsync(host, owner.CompanyId, DateTime.UtcNow.AddYears(1));
        // Контроль: з оплатою ті самі запити доходять до самої дії.
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync("edit-policy", policy)).StatusCode);
        Assert.NotEqual(HttpStatusCode.PaymentRequired,
            (await client.PostAsJsonAsync("work-shifts/manual", shift)).StatusCode);

        await SetActiveUntilAsync(host, owner.CompanyId, DateTime.UtcNow.AddDays(-40));

        Assert.Equal(HttpStatusCode.PaymentRequired, (await client.PutAsJsonAsync("edit-policy", policy)).StatusCode);
        Assert.Equal(HttpStatusCode.PaymentRequired,
            (await client.PostAsJsonAsync("work-shifts/manual", shift)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("edit-policy")).StatusCode);
    }

    [Fact]
    public async Task Actions_made_offline_before_the_restriction_are_still_accepted_for_two_weeks()
    {
        await using var host = Enforcing(stubPayments: true);
        var (client, owner) = await NewOwnerAsync(host);
        await client.PostAsJsonAsync("subscription/pay", new PayDto("month"));
        var locationId = (await (await client.PostAsJsonAsync("locations", new CreateLocationDto(
            "Склад", await IdOfAsync(client, "location-types", "склад"), null, 50, 30))).ReadAsync<LocationDto>()).Id;
        var early = await NewToolAsync(client);
        var late = await NewToolAsync(client);
        var cutOff = await NewToolAsync(client);

        // Обмеження почалось 5 днів тому (період закінчився 35 днів тому).
        await SetActiveUntilAsync(host, owner.CompanyId, DateTime.UtcNow.AddDays(-35));
        SyncActionDto Take(Guid tool, TimeSpan ago) => Action(SyncActionTypes.ToolTake,
            new SyncActionData { ToolId = tool, LocationId = locationId }) with
        {
            OccurredAt = DateTime.UtcNow - ago
        };
        var accepted = await (await client.PostAsJsonAsync("sync", new SyncRequestDto(null, [
            Take(early, TimeSpan.FromDays(10)), Take(late, TimeSpan.FromHours(1))]))).ReadAsync<SyncResponseDto>();

        Assert.Equal("applied", accepted.Results[0].Status);
        Assert.Equal("rejected", accepted.Results[1].Status);

        // Минуло понад 14 днів після початку обмеження: пізні дії вже не приймаються.
        await SetActiveUntilAsync(host, owner.CompanyId, DateTime.UtcNow.AddDays(-50));
        var tooLate = await (await client.PostAsJsonAsync("sync", new SyncRequestDto(null, [
            Take(cutOff, TimeSpan.FromDays(40))]))).ReadAsync<SyncResponseDto>();
        Assert.Equal("rejected", tooLate.Results.Single().Status);
    }

    [Fact]
    public async Task Reminders_start_a_week_before_then_every_three_days_without_duplicates()
    {
        await using var host = Enforcing(stubPayments: true);
        var (client, owner) = await NewOwnerAsync(host);
        await client.PostAsJsonAsync("subscription/pay", new PayDto("month"));
        var until = (await StatusAsync(client)).ActiveUntil!.Value;
        var role = await IdOfAsync(client, "roles", "worker");
        await client.PostAsJsonAsync("users", new CreateUserDto("Працівник", Username(), role));

        SubscriptionReminderJob NewJob() => new(
            host.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<SubscriptionReminderJob>.Instance);

        async Task<int> OwnersAsync()
        {
            using var scope = host.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            return await context.NotificationOutbox.AsNoTracking().CountAsync(x =>
                x.Kind == "subscription" && x.UserId == new Domain.Models.Users.UserId(owner.Id));
        }

        // У тестовій базі є й чужі компанії, тож рахуємо лише чергу цього власника компанії.
        await NewJob().RunAsync(CancellationToken.None, until.AddDays(-8));
        var tooEarly = await OwnersAsync();
        await NewJob().RunAsync(CancellationToken.None, until.AddDays(-6.5));
        var firstWeek = await OwnersAsync();
        await NewJob().RunAsync(CancellationToken.None, until.AddDays(-5));
        var sameSlot = await OwnersAsync();
        await NewJob().RunAsync(CancellationToken.None, until.AddDays(-3.5));
        var nextSlot = await OwnersAsync();
        // Після закінчення: і в додатковий місяць, і після нього нагадування тривають.
        await NewJob().RunAsync(CancellationToken.None, until.AddDays(40));
        var afterGrace = await OwnersAsync();

        Assert.Equal(0, tooEarly);
        Assert.Equal(1, firstWeek);
        Assert.Equal(1, sameSlot);
        Assert.Equal(2, nextSlot);
        Assert.Equal(3, afterGrace);

        // Сповіщення адресовані лише власнику компанії.
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var items = await context.NotificationOutbox.AsNoTracking()
            .Where(x => x.Kind == "subscription" && x.UserId == new Domain.Models.Users.UserId(owner.Id)).ToListAsync();
        Assert.Equal(3, items.Count);
        Assert.All(items, i => Assert.Equal("/subscription", i.Route));
        Assert.DoesNotContain(items, i => i.UserId != new Domain.Models.Users.UserId(owner.Id));
    }

    private static string Username() => $"w{Guid.NewGuid():N}"[..16];

    private static SyncActionDto Action(string type, SyncActionData data) =>
        new(Guid.NewGuid(), type, DateTime.UtcNow, null, data,
        [
            new SyncFileDto("photo", "p.png", "image/png",
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==")
        ]);

    private static async Task<Guid> NewToolAsync(HttpClient client) =>
        (await (await client.PostAsJsonAsync("tools", new CreateToolDto(
                await IdOfAsync(client, "tool-types", "дриль"), null, null,
                await IdOfAsync(client, "tool-statuses", "доступний"), $"sn-{Guid.NewGuid():N}"[..12], 10m)))
            .ReadAsync<ToolDto>()).Id;
}
