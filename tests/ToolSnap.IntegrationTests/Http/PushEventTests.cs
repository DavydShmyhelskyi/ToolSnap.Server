using System.Net.Http.Json;
using System.Text.Json;
using Api.DTOs;
using Application.Common.Interfaces.Services;
using Application.Entities.Sync;
using Domain.Models.Notifications;
using Domain.Models.Users;
using Infrastructure.BackgroundJobs;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Push про передачі інструмента й техніки та про критичні несправності.</summary>
[Collection(ApiCollection.Name)]
public class PushEventTests(ApiFactory factory)
{
    private const string Pixel =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    private sealed record Site(
        TestCompany Company, UserDto Sender, HttpClient SenderClient, UserDto Receiver, HttpClient ReceiverClient,
        Guid Location);

    private sealed class RecordingPush : INotificationService
    {
        public List<(string Device, PushMessage Message)> Sent { get; } = [];

        public Task<PushOutcome> SendPushAsync(string deviceId, PushMessage message, CancellationToken cancellationToken)
        {
            Sent.Add((deviceId, message));
            return Task.FromResult(PushOutcome.Delivered);
        }
    }

    private static async Task<Guid> IdOfAsync(HttpClient client, string list, string title)
        => (await (await client.GetAsync(list)).ReadAsync<List<JsonElement>>())
            .Single(x => x.GetProperty("title").GetString() == title)
            .GetProperty("id").GetGuid();

    private static async Task<Guid> CreatedIdAsync<TBody>(HttpClient client, string route, TBody body)
        => (await (await client.PostAsJsonAsync(route, body)).ReadAsync<JsonElement>()).GetProperty("id").GetGuid();

    private async Task<Site> SiteAsync()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (sender, senderClient) = await company.AddUserAsync("worker");
        var (receiver, receiverClient) = await company.AddUserAsync("worker");
        var location = await CreatedIdAsync(company.Client, "locations", new CreateLocationDto(
            $"loc-{Guid.NewGuid():N}", await IdOfAsync(company.Client, "location-types", "склад"), null, 50, 30));
        return new Site(company, sender, senderClient, receiver, receiverClient, location);
    }

    private static SyncFileDto Photo(string kind = "photo") => new(kind, "p.png", "image/png", Pixel);

    private static SyncActionDto Action(string type, SyncActionData data, params SyncFileDto[] files) =>
        new(Guid.NewGuid(), type, DateTime.UtcNow, null, data, files);

    private static async Task SyncAsync(HttpClient client, SyncActionDto action)
    {
        var response = await (await client.PostAsJsonAsync("sync", new SyncRequestDto(null, [action])))
            .ReadAsync<SyncResponseDto>();
        Assert.Equal("applied", response.Results[0].Status);
    }

    private static async Task<Guid> HeldToolAsync(Site site)
    {
        var tool = await CreatedIdAsync(site.Company.Client, "tools", new CreateToolDto(
            await IdOfAsync(site.Company.Client, "tool-types", "дриль"), null, null,
            await IdOfAsync(site.Company.Client, "tool-statuses", "доступний"), $"sn-{Guid.NewGuid():N}"[..12], 100m));
        await SyncAsync(site.SenderClient, Action(SyncActionTypes.ToolTake,
            new SyncActionData { ToolId = tool, LocationId = site.Location, Latitude = 50, Longitude = 30 }, Photo()));
        return tool;
    }

    private static async Task<(Guid Id, string Plate)> VehicleAsync(Site site)
    {
        var client = site.Company.Client;
        var category = (await (await client.GetAsync("vehicle-categories")).ReadAsync<List<JsonElement>>())
            .First(c => c.GetProperty("title").GetString() == "бетонозмішувач").GetProperty("id").GetGuid();
        var status = (await (await client.GetAsync("vehicle-statuses")).ReadAsync<List<JsonElement>>())[0]
            .GetProperty("id").GetGuid();
        var plate = $"BM{Random.Shared.Next(1000, 9999)}XX";
        var vehicle = await CreatedIdAsync(client, "vehicles", new CreateVehicleDto(
            category, status, null, null, plate, null, 2020, 100m));
        await SyncAsync(site.SenderClient, Action(SyncActionTypes.VehicleTake,
            new SyncActionData { VehicleId = vehicle, LocationId = site.Location, Usage = 10 },
            Photo("front"), Photo("back"), Photo("left"), Photo("right"), Photo("dashboard")));
        return (vehicle, plate);
    }

    private static Task<Guid> OfferAsync(Site site, Guid tool) => CreatedIdAsync(site.SenderClient,
        "tool-transfers", new InitiateToolTransferDto(site.Sender.Id, site.Receiver.Id, tool));

    /// <summary>Як телефон: прийняття з фото, через чергу дій.</summary>
    private static Task AcceptAsync(Site site, Guid transfer) => SyncAsync(site.ReceiverClient,
        Action(SyncActionTypes.TransferAccept, new SyncActionData
        { TransferId = transfer, LocationId = site.Location, Latitude = 50, Longitude = 30 }, Photo()));

    private async Task<List<NotificationOutboxItem>> QueuedAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var id = new UserId(userId);
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().NotificationOutbox
            .AsNoTracking().Where(x => x.UserId == id).OrderBy(x => x.CreatedAt).ToListAsync();
    }

    private async Task EnglishAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var id = new UserId(userId);
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Users.IgnoreQueryFilters()
            .Where(u => u.Id == id).ExecuteUpdateAsync(u => u.SetProperty(x => x.LanguageCode, "en"));
    }

    /// <summary>Проходить чергу; чужі давні записи прибирає, щоб вони не заступали наші.</summary>
    private async Task<RecordingPush> DispatchAsync(params Guid[] users)
    {
        var ids = users.Select(u => new UserId(u)).ToList();
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().NotificationOutbox
                .Where(x => x.Status == OutboxStatuses.Pending && !ids.Contains(x.UserId))
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, OutboxStatuses.Skipped));

        var push = new RecordingPush();
        var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddScoped<INotificationService>(_ => push)));
        await new NotificationDispatcherJob(host.Services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<NotificationDispatcherJob>.Instance).RunAsync(CancellationToken.None);
        return push;
    }

    [Fact]
    public async Task A_tool_handover_tells_the_receiver_and_the_answer_tells_the_sender()
    {
        var site = await SiteAsync();
        await EnglishAsync(site.Receiver.Id);
        var accepted = await OfferAsync(site, await HeldToolAsync(site));
        var offer = Assert.Single(await QueuedAsync(site.Receiver.Id));

        await AcceptAsync(site, accepted);
        var declined = await OfferAsync(site, await HeldToolAsync(site));
        (await site.ReceiverClient.PatchAsJsonAsync($"tool-transfers/{declined}/reject",
            new RespondToToolTransferDto(site.Receiver.Id))).EnsureSuccessStatusCode();
        var answers = await QueuedAsync(site.Sender.Id);

        Assert.Equal((OutboxKinds.ToolTransferNew, "/transfers", "A tool is being handed to you"),
            (offer.Kind, offer.Route, offer.Title));
        Assert.Equal($"transfer:{accepted:N}:new", offer.DedupKey);
        Assert.Contains(site.Sender.FullName, offer.Body);
        Assert.Equal(["Передачу прийнято", "Передачу відхилено"], answers.Select(a => a.Title));
        Assert.All(answers, a => Assert.Equal("/transfers", a.Route));
        Assert.Contains(site.Receiver.FullName, answers[0].Body);
    }

    [Fact]
    public async Task A_cancelled_or_answered_handover_is_not_pushed_and_nothing_goes_without_a_session()
    {
        var site = await SiteAsync();
        var device = $"fid-{Guid.NewGuid():N}";
        (await site.ReceiverClient.PatchAsJsonAsync($"users/{site.Receiver.Id}/fcm-token",
            new SetUserFcmTokenDto(device))).EnsureSuccessStatusCode();
        var cancelled = await OfferAsync(site, await HeldToolAsync(site));
        (await site.SenderClient.PatchAsJsonAsync($"tool-transfers/{cancelled}/cancel",
            new CancelToolTransferDto(site.Sender.Id))).EnsureSuccessStatusCode();
        var waiting = await OfferAsync(site, await HeldToolAsync(site));

        var push = await DispatchAsync(site.Receiver.Id);
        var queued = await QueuedAsync(site.Receiver.Id);

        var sent = Assert.Single(push.Sent.Where(s => s.Device == device));
        Assert.Equal("/transfers", sent.Message.Route);
        Assert.Equal(OutboxStatuses.Skipped, queued.Single(q => q.ReferenceId == cancelled).Status);
        Assert.Equal(OutboxStatuses.Sent, queued.Single(q => q.ReferenceId == waiting).Status);
        // Відправник пристрою не реєстрував: його відповідь лишається в черзі.
        await AcceptAsync(site, waiting);
        var silent = await DispatchAsync(site.Sender.Id);
        Assert.Empty(silent.Sent);
        Assert.Equal(OutboxStatuses.Pending, Assert.Single(await QueuedAsync(site.Sender.Id)).Status);
    }

    [Fact]
    public async Task A_vehicle_handover_leads_to_the_vehicle_screen()
    {
        var site = await SiteAsync();
        var (vehicle, plate) = await VehicleAsync(site);
        var id = await CreatedIdAsync(site.SenderClient, "vehicle-transfers",
            new InitiateVehicleTransferDto(vehicle, site.Sender.Id, site.Receiver.Id));
        var offer = Assert.Single(await QueuedAsync(site.Receiver.Id));

        (await site.ReceiverClient.PatchAsJsonAsync($"vehicle-transfers/{id}/reject",
            new RespondToVehicleTransferDto(site.Receiver.Id))).EnsureSuccessStatusCode();
        var answer = Assert.Single(await QueuedAsync(site.Sender.Id));

        Assert.Equal((OutboxKinds.VehicleTransferNew, "/vehicles", "Вам передають техніку"),
            (offer.Kind, offer.Route, offer.Title));
        Assert.Contains(plate, offer.Body);
        Assert.Equal(("Передачу відхилено", "/vehicles"), (answer.Title, answer.Route));
    }

    [Fact]
    public async Task Only_a_broken_tool_or_vehicle_alerts_admins_besides_accidents()
    {
        var site = await SiteAsync();
        var tool = await HeldToolAsync(site);
        var (vehicle, _) = await VehicleAsync(site);
        SyncActionDto Report(SyncActionData data) => Action(SyncActionTypes.DamageReport, data, Photo());

        await SyncAsync(site.SenderClient, Report(new SyncActionData
        { ToolId = tool, Stage = "card", Severity = "partial", Description = "подряпина" }));
        await SyncAsync(site.SenderClient, Report(new SyncActionData
        { ToolId = tool, Stage = "card", Severity = "broken", Description = "не вмикається" }));
        await SyncAsync(site.SenderClient, Report(new SyncActionData
        {
            VehicleId = vehicle,
            Stage = "card",
            Severity = "broken",
            ReportType = "engine",
            Description = "стукає двигун"
        }));
        await SyncAsync(site.SenderClient, Report(new SyncActionData
        {
            VehicleId = vehicle,
            Stage = "card",
            Severity = "broken",
            ReportType = "accident",
            Description = "зіткнення"
        }));
        var alerts = await QueuedAsync(site.Company.Owner.Id);

        Assert.Equal(
            [("critical_damage", "Інструмент не працює"), ("critical_damage", "Критична несправність техніки"),
                ("accident", "ДТП")],
            alerts.Select(a => (a.Kind, a.Title)));
        Assert.All(alerts, a => Assert.Equal("/notifications", a.Route));
        Assert.Empty(await QueuedAsync(site.Sender.Id));
    }
}
