using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.DTOs;
using Application.Common.Interfaces.Services;
using Infrastructure.BackgroundJobs;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using Domain.Models.Notifications;

namespace ToolSnap.IntegrationTests.Http;

[Collection(ApiCollection.Name)]
public class ToolRulesTests(ApiFactory factory)
{
    private sealed record Taken(TestCompany Company, ToolDto Tool, Guid LocationId, Guid DetectedId, Guid AssignmentId);

    private static async Task<Guid> IdOfAsync(HttpClient client, string list, string title)
        => (await (await client.GetAsync(list)).ReadAsync<List<JsonElement>>())
            .Single(x => x.GetProperty("title").GetString() == title)
            .GetProperty("id").GetGuid();

    private static async Task<Guid> CreatedIdAsync<TBody>(HttpClient client, string route, TBody body)
        => (await (await client.PostAsJsonAsync(route, body)).ReadAsync<JsonElement>()).GetProperty("id").GetGuid();

    /// <summary>Компанія з інструментом, узятим її власником.</summary>
    private async Task<Taken> TakeToolAsync(DateTime? dueAt = null)
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;

        var tool = await (await client.PostAsJsonAsync("tools", new CreateToolDto(
                await IdOfAsync(client, "tool-types", "дриль"), null, null,
                await IdOfAsync(client, "tool-statuses", "доступний"), null, 1500m)))
            .ReadAsync<ToolDto>();
        var location = await CreatedIdAsync(client, "locations", new CreateLocationDto(
            $"loc-{Guid.NewGuid():N}", await IdOfAsync(client, "location-types", "склад"), null, 50, 30));
        var session = await CreatedIdAsync(client, "photo-sessions", new CreatePhotoSessionDto(
            50, 30, await IdOfAsync(client, "action-types", "take")));
        var detected = await CreatedIdAsync(client, "detected-tools", new CreateDetectedToolDto(
            session, tool.ToolTypeId ?? await IdOfAsync(client, "tool-types", "дриль"),
            null, null, null, 0.9f, false));
        var assignment = await CreatedIdAsync(client, "tool-assignments", new CreateToolAssignmentDto(
            detected, tool.Id, company.Owner.Id, location, dueAt));

        return new Taken(company, tool, location, detected, assignment);
    }

    private sealed record UpdateWithoutPrice(string SerialNumber);

    [Fact]
    public async Task Tool_price_is_saved_and_survives_an_update_without_price()
    {
        var taken = await TakeToolAsync();
        var client = taken.Company.Client;

        var untouched = await (await client.PutAsJsonAsync($"tools/{taken.Tool.Id}", new UpdateWithoutPrice("sn-1")))
            .ReadAsync<ToolDto>();
        var changed = await (await client.PutAsJsonAsync($"tools/{taken.Tool.Id}",
                new UpdateToolDto(null, null, null, "sn-1", 99m)))
            .ReadAsync<ToolDto>();

        Assert.Equal(1500m, taken.Tool.Price);
        Assert.Equal(1500m, untouched.Price);
        Assert.Equal(99m, changed.Price);
    }

    [Fact]
    public async Task A_taken_tool_cannot_be_taken_again_or_transferred_twice()
    {
        var taken = await TakeToolAsync();
        var client = taken.Company.Client;
        var worker = (await taken.Company.AddUserAsync("worker")).User;

        var again = await client.PostAsJsonAsync("tool-assignments", new CreateToolAssignmentDto(
            taken.DetectedId, taken.Tool.Id, worker.Id, taken.LocationId));
        var first = await client.PostAsJsonAsync("tool-transfers",
            new InitiateToolTransferDto(taken.Company.Owner.Id, worker.Id, taken.Tool.Id));
        var second = await client.PostAsJsonAsync("tool-transfers",
            new InitiateToolTransferDto(taken.Company.Owner.Id, worker.Id, taken.Tool.Id));

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.True(first.IsSuccessStatusCode, await first.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    private sealed class CountingPush : INotificationService
    {
        public List<PushMessage> Sent { get; } = [];

        public Task<PushOutcome> SendPushAsync(string deviceId, PushMessage message, CancellationToken cancellationToken)
        {
            Sent.Add(message);
            return Task.FromResult(PushOutcome.Delivered);
        }
    }

    /// <summary>Нагадування вже в черзі, а видачу скасовано (чи повернуто) до розсилки.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_queued_reminder_is_sent_only_while_the_tool_is_still_taken(bool cancelled)
    {
        var taken = await TakeToolAsync(dueAt: DateTime.UtcNow.AddMinutes(30));
        (await taken.Company.Client.PatchAsJsonAsync($"users/{taken.Company.Owner.Id}/fcm-token",
            new SetUserFcmTokenDto($"token-{Guid.NewGuid():N}"))).EnsureSuccessStatusCode();
        var push = new CountingPush();
        var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddScoped<INotificationService>(_ => push)));
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().NotificationOutbox
                .Where(x => x.Status == OutboxStatuses.Pending)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, OutboxStatuses.Skipped));
        await new DeadlineCheckerJob(
            host.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<DeadlineCheckerJob>.Instance)
            .RunAsync(CancellationToken.None);
        if (cancelled)
            (await taken.Company.Client.PatchAsJsonAsync($"tool-assignments/{taken.AssignmentId}/cancel",
                new { reason = "помилка" })).EnsureSuccessStatusCode();

        await new NotificationDispatcherJob(
            host.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<NotificationDispatcherJob>.Instance)
            .RunAsync(CancellationToken.None);

        var sent = push.Sent.Where(m => m.ReminderId == taken.AssignmentId).ToList();
        if (cancelled)
            Assert.Empty(sent);
        else
            Assert.Equal("/return", Assert.Single(sent).Route);
        using var check = factory.Services.CreateScope();
        var item = await check.ServiceProvider.GetRequiredService<ApplicationDbContext>().NotificationOutbox
            .AsNoTracking().SingleAsync(x => x.ReferenceId == taken.AssignmentId);
        Assert.Equal(cancelled ? OutboxStatuses.Skipped : OutboxStatuses.Sent, item.Status);
    }

    private sealed class FakePush(string deliverableToken) : INotificationService
    {
        public bool Online { get; set; }

        public Task<PushOutcome> SendPushAsync(string deviceId, PushMessage message, CancellationToken cancellationToken)
            => Task.FromResult(!Online ? PushOutcome.Retry
                : deviceId == deliverableToken ? PushOutcome.Delivered : PushOutcome.InvalidToken);
    }

    [Fact]
    public async Task Deadline_reminder_shows_exact_kyiv_time_not_invariant_date()
    {
        var now = DateTime.UtcNow;
        var dueAt = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Utc)
            .AddMinutes(30);
        var taken = await TakeToolAsync(dueAt);
        var job = new DeadlineCheckerJob(
            factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<DeadlineCheckerJob>.Instance);

        await job.RunAsync(CancellationToken.None);

        using var scope = factory.Services.CreateScope();
        var item = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().NotificationOutbox
            .AsNoTracking()
            .SingleAsync(x => x.ReferenceId == taken.AssignmentId);
        var kyiv = Application.Common.Settings.NotificationTime.Resolve("Europe/Kyiv");
        var expected = TimeZoneInfo.ConvertTimeFromUtc(dueAt, kyiv)
            .ToString("dd.MM.yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);

        Assert.StartsWith($"Повернути до {expected}. Видано ", item.Body);
        Assert.DoesNotContain("/", item.Body);
        Assert.DoesNotContain("хв", item.Body);
    }

    // Нова семантика (docs/services.md, рішення 1, 2026-12-10): нагадування вважається
    // надісланим у мить постановки в чергу. Раніше цей тест перевіряв «позначено лише після
    // доставки» (Reminder_is_marked_sent_only_after_a_successful_send); тепер доставку з
    // повторами веде сервіс сповіщень, а позначка й запис у черзі пишуться в одній транзакції.
    [Fact]
    public async Task Reminder_is_marked_sent_together_with_queueing_even_if_push_fails()
    {
        var taken = await TakeToolAsync(dueAt: DateTime.UtcNow.AddMinutes(30));
        var token = $"token-{Guid.NewGuid():N}";
        (await taken.Company.Client.PatchAsJsonAsync($"users/{taken.Company.Owner.Id}/fcm-token",
            new SetUserFcmTokenDto(token))).EnsureSuccessStatusCode();

        var push = new FakePush(token);
        await using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddScoped<INotificationService>(_ => push)));
        var job = new DeadlineCheckerJob(
            host.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<DeadlineCheckerJob>.Instance);

        async Task<(DateTime? SentAt, int Queued)> StateAsync()
        {
            using var scope = host.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var all = await context.ToolAssignments.IgnoreQueryFilters().AsNoTracking()
                .Where(a => a.UserId == new Domain.Models.Users.UserId(taken.Company.Owner.Id))
                .ToListAsync();
            var assignment = Assert.Single(all);
            var queued = await context.NotificationOutbox.AsNoTracking()
                .CountAsync(x => x.ReferenceId == assignment.Id.Value);
            return (assignment.ReminderSentAt, queued);
        }

        var dispatcher = new NotificationDispatcherJob(
            host.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<NotificationDispatcherJob>.Instance);

        await job.RunAsync(CancellationToken.None);
        var afterQueue = await StateAsync();
        // Невдала доставка позначку не знімає; повторний прохід не ставить друге нагадування.
        await dispatcher.RunAsync(CancellationToken.None);
        await job.RunAsync(CancellationToken.None);
        var afterSecondPass = await StateAsync();

        Assert.NotNull(afterQueue.SentAt);
        Assert.Equal(1, afterQueue.Queued);
        Assert.NotNull(afterSecondPass.SentAt);
        Assert.Equal(1, afterSecondPass.Queued);
    }

    [Fact]
    public async Task A_moved_due_date_is_reminded_again()
    {
        var taken = await TakeToolAsync(dueAt: DateTime.UtcNow.AddMinutes(30));
        var job = new DeadlineCheckerJob(
            factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<DeadlineCheckerJob>.Instance);
        await job.RunAsync(CancellationToken.None);

        (await taken.Company.Client.PatchAsJsonAsync($"tool-assignments/{taken.AssignmentId}/due",
            new { dueAt = DateTime.UtcNow.AddMinutes(50) })).EnsureSuccessStatusCode();
        await job.RunAsync(CancellationToken.None);

        using var scope = factory.Services.CreateScope();
        Assert.Equal(2, await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().NotificationOutbox
            .CountAsync(x => x.ReferenceId == taken.AssignmentId));
    }

    [Fact]
    public async Task Reminder_queued_before_the_change_gets_its_mark_on_the_next_scan()
    {
        // Записи, поставлені за старою семантикою: у черзі вже є, а позначки у видачі немає.
        var taken = await TakeToolAsync(dueAt: DateTime.UtcNow.AddMinutes(30));
        using (var scope = factory.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<Application.Common.Interfaces.ITenantControl>().DisableIsolation();
            await scope.ServiceProvider.GetRequiredService<Application.Common.Interfaces.Repositories.INotificationOutbox>()
                .EnqueueAsync(new Domain.Models.Users.UserId(taken.Company.Owner.Id), "deadline",
                    $"deadline:{taken.AssignmentId}", taken.AssignmentId, "Т", "Т", "/tools", CancellationToken.None);
        }
        var job = new DeadlineCheckerJob(
            factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<DeadlineCheckerJob>.Instance);

        await job.RunAsync(CancellationToken.None);

        using var check = factory.Services.CreateScope();
        var context = check.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var assignment = await context.ToolAssignments.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(a => a.Id == new Domain.Models.ToolAssignments.ToolAssignmentId(taken.AssignmentId));
        Assert.NotNull(assignment.ReminderSentAt);
        Assert.Equal(1, await context.NotificationOutbox.AsNoTracking()
            .CountAsync(x => x.DedupKey == $"deadline:{taken.AssignmentId}"));
    }
}
