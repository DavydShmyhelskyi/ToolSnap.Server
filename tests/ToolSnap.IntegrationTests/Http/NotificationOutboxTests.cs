using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Domain.Models.Notifications;
using Domain.Models.Users;
using Infrastructure.BackgroundJobs;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net.Http.Json;
using Api.DTOs;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Черга сповіщень: без дублікатів, з повторами, з видаленням недійсних токенів.</summary>
[Collection(ApiCollection.Name)]
public class NotificationOutboxTests(ApiFactory factory)
{
    private sealed class ScriptedPush(PushOutcome outcome) : INotificationService
    {
        public PushOutcome Outcome { get; set; } = outcome;
        public List<(string Device, PushMessage Message)> Sent { get; } = [];

        public Task<PushOutcome> SendPushAsync(string deviceId, PushMessage message, CancellationToken cancellationToken)
        {
            Sent.Add((deviceId, message));
            return Task.FromResult(Outcome);
        }
    }

    private sealed record Setup(
        WebApplicationFactory<Program> Host, TestCompany Company, ScriptedPush Push, NotificationDispatcherJob Dispatcher,
        string? Device)
    {
        public UserId Owner => new(Company.Owner.Id);
    }

    private async Task<Setup> NewAsync(PushOutcome outcome, bool withDevice = true)
    {
        // Свій ідентифікатор у кожного тесту: у спільній базі лежать і чужі пристрої.
        var device = withDevice ? $"fid-{Guid.NewGuid():N}" : null;
        // Діспетчер бере по 50 найстаріших сповіщень на прохід, а спільна база тримає чужі,
        // що лишились від інших тестів: прибираємо їх, щоб вони не заступали наші.
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().NotificationOutbox
                .Where(x => x.Status == OutboxStatuses.Pending)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, OutboxStatuses.Skipped));

        var company = await TestCompany.RegisterAsync(factory);
        if (device is not null)
            (await company.Client.PatchAsJsonAsync($"users/{company.Owner.Id}/fcm-token",
                new SetUserFcmTokenDto(device))).EnsureSuccessStatusCode();

        var push = new ScriptedPush(outcome);
        var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddScoped<INotificationService>(_ => push)));
        return new Setup(host, company, push, new NotificationDispatcherJob(
            host.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<NotificationDispatcherJob>.Instance),
            device);
    }

    private static async Task<bool> EnqueueAsync(Setup setup, string key, Guid? reference = null)
    {
        using var scope = setup.Host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<Application.Common.Interfaces.ITenantControl>().DisableIsolation();
        return await scope.ServiceProvider.GetRequiredService<INotificationOutbox>().EnqueueAsync(
            setup.Owner, "test", key, reference, "Заголовок", "Текст", "/tools", CancellationToken.None);
    }

    private static async Task<NotificationOutboxItem> ItemAsync(Setup setup, string key)
    {
        using var scope = setup.Host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await context.NotificationOutbox.AsNoTracking().SingleAsync(x => x.DedupKey == key);
    }

    private static async Task<string?> StoredDeviceAsync(Setup setup)
    {
        using var scope = setup.Host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (await context.UserDevices.AsNoTracking().Where(d => d.UserId == setup.Owner).ToListAsync())
            .Select(d => d.FcmToken).SingleOrDefault();
    }

    [Fact]
    public async Task The_same_notification_is_queued_and_sent_once_even_after_a_restart()
    {
        var setup = await NewAsync(PushOutcome.Delivered);
        var key = $"once:{Guid.NewGuid():N}";

        var first = await EnqueueAsync(setup, key);
        var duplicate = await EnqueueAsync(setup, key);
        await setup.Dispatcher.RunAsync(CancellationToken.None);

        // «Перезапуск»: новий вузол, той самий ключ.
        var restarted = await NewAsync(PushOutcome.Delivered);
        var again = await EnqueueAsync(setup with { Host = restarted.Host }, key);
        await setup.Dispatcher.RunAsync(CancellationToken.None);

        Assert.True(first);
        Assert.False(duplicate);
        Assert.False(again);
        Assert.Equal(setup.Device, Assert.Single(setup.Push.Sent.Where(s => s.Device == setup.Device)).Device);
        Assert.Equal("/tools", setup.Push.Sent.First(s => s.Device == setup.Device).Message.Route);
        Assert.Equal(OutboxStatuses.Sent, (await ItemAsync(setup, key)).Status);
    }

    /// <summary>Перший push висить довше за оренду, і тим часом черга дістається другому екземпляру.</summary>
    private sealed class SlowFirstPush(Func<Task> meanwhile) : INotificationService
    {
        public List<string> Titles { get; } = [];

        public async Task<PushOutcome> SendPushAsync(string deviceId, PushMessage message, CancellationToken cancellationToken)
        {
            Titles.Add(message.Title);
            if (Titles.Count == 1) await meanwhile();
            return PushOutcome.Delivered;
        }
    }

    [Fact]
    public async Task A_slow_worker_does_not_make_the_other_one_send_the_same_reminder_twice()
    {
        var setup = await NewAsync(PushOutcome.Delivered);
        var started = DateTime.UtcNow.AddSeconds(5);
        SlowFirstPush push = null!;
        NotificationDispatcherJob other = null!;
        push = new SlowFirstPush(async () =>
            await other.RunAsync(CancellationToken.None, started + NotificationDispatcherJob.Lease + TimeSpan.FromMinutes(1)));
        var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddScoped<INotificationService>(_ => push)));
        NotificationDispatcherJob Job() => new(
            host.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<NotificationDispatcherJob>.Instance);
        other = Job();
        foreach (var title in new[] { "перше", "друге" })
        {
            using var scope = host.Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<Application.Common.Interfaces.ITenantControl>().DisableIsolation();
            await scope.ServiceProvider.GetRequiredService<INotificationOutbox>().EnqueueAsync(
                setup.Owner, "test", $"{title}:{Guid.NewGuid():N}", null, title, "Текст", "/tools",
                CancellationToken.None);
        }

        await Job().RunAsync(CancellationToken.None, started);

        Assert.Equal(1, push.Titles.Count(t => t == "друге"));
    }

    [Fact]
    public async Task A_failed_send_is_retried_with_growing_pauses_and_then_given_up()
    {
        var setup = await NewAsync(PushOutcome.Retry);
        var key = $"retry:{Guid.NewGuid():N}";
        await EnqueueAsync(setup, key);
        var clock = DateTime.UtcNow;

        await setup.Dispatcher.RunAsync(CancellationToken.None, clock);
        var first = await ItemAsync(setup, key);
        // Рано: пауза ще не минула.
        await setup.Dispatcher.RunAsync(CancellationToken.None, clock.AddSeconds(30));
        Assert.Single(setup.Push.Sent.Where(s => s.Device == setup.Device));

        for (var attempt = 1; attempt < 6; attempt++)
        {
            clock = (await ItemAsync(setup, key)).NextAttemptAt.AddSeconds(1);
            await setup.Dispatcher.RunAsync(CancellationToken.None, clock);
        }

        var last = await ItemAsync(setup, key);
        Assert.Equal(1, first.Attempts);
        Assert.Equal(OutboxStatuses.Failed, last.Status);
        Assert.Equal(6, setup.Push.Sent.Count(s => s.Device == setup.Device));
        Assert.Equal(setup.Device, await StoredDeviceAsync(setup));
    }

    [Fact]
    public async Task An_invalid_device_id_is_forgotten()
    {
        var setup = await NewAsync(PushOutcome.InvalidToken);
        var key = $"invalid:{Guid.NewGuid():N}";
        await EnqueueAsync(setup, key);

        await setup.Dispatcher.RunAsync(CancellationToken.None);

        Assert.Null(await StoredDeviceAsync(setup));
        Assert.Equal(OutboxStatuses.Skipped, (await ItemAsync(setup, key)).Status);
    }

    [Fact]
    public async Task Without_a_device_or_firebase_the_notification_waits_instead_of_being_lost()
    {
        var setup = await NewAsync(PushOutcome.NotConfigured, withDevice: false);
        var key = $"wait:{Guid.NewGuid():N}";
        await EnqueueAsync(setup, key);

        await setup.Dispatcher.RunAsync(CancellationToken.None);
        var noDevice = await ItemAsync(setup, key);

        (await setup.Company.Client.PatchAsJsonAsync($"users/{setup.Company.Owner.Id}/fcm-token",
            new SetUserFcmTokenDto("fid-late"))).EnsureSuccessStatusCode();
        await setup.Dispatcher.RunAsync(CancellationToken.None, noDevice.NextAttemptAt.AddSeconds(1));
        var noFirebase = await ItemAsync(setup, key);

        setup.Push.Outcome = PushOutcome.Delivered;
        await setup.Dispatcher.RunAsync(CancellationToken.None, noFirebase.NextAttemptAt.AddSeconds(1));

        Assert.Equal(OutboxStatuses.Pending, noDevice.Status);
        Assert.Equal(OutboxStatuses.Pending, noFirebase.Status);
        Assert.Equal(OutboxStatuses.Sent, (await ItemAsync(setup, key)).Status);
        Assert.Equal("fid-late", Assert.Single(setup.Push.Sent.Where(s => s.Device == "fid-late")
            .TakeLast(1)).Device);
    }

    /// <summary>Push, що відповідає повільно: обидва споживачі встигають почати прохід.</summary>
    private sealed class SlowPush : INotificationService
    {
        private int _count;
        public int Count => _count;

        public async Task<PushOutcome> SendPushAsync(string deviceId, PushMessage message, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _count);
            await Task.Delay(300, cancellationToken);
            return PushOutcome.Delivered;
        }
    }

    [Fact]
    public async Task Two_dispatchers_running_at_once_send_each_notification_once()
    {
        var setup = await NewAsync(PushOutcome.Delivered);
        var push = new SlowPush();
        await using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddScoped<INotificationService>(_ => push)));
        var keys = Enumerable.Range(0, 5).Select(i => $"pair:{i}:{Guid.NewGuid():N}").ToList();
        foreach (var key in keys)
            await EnqueueAsync(setup with { Host = host }, key);

        NotificationDispatcherJob Dispatcher() => new(
            host.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<NotificationDispatcherJob>.Instance);
        var results = await Task.WhenAll(
            Dispatcher().RunAsync(CancellationToken.None),
            Dispatcher().RunAsync(CancellationToken.None));

        Assert.Equal(keys.Count, results.Sum());
        Assert.Equal(keys.Count, push.Count);
        foreach (var key in keys)
            Assert.Equal(OutboxStatuses.Sent, (await ItemAsync(setup, key)).Status);
    }

    [Fact]
    public async Task A_claimed_item_is_taken_by_another_dispatcher_after_the_lease_expires()
    {
        var setup = await NewAsync(PushOutcome.Delivered);
        var key = $"lease:{Guid.NewGuid():N}";
        await EnqueueAsync(setup, key);
        var clock = DateTime.UtcNow;

        // «Процес» захопив запис і впав, не обробивши його.
        using (var scope = setup.Host.Services.CreateScope())
        {
            var claimed = await scope.ServiceProvider.GetRequiredService<INotificationOutbox>()
                .ClaimDueAsync(clock, 50, NotificationDispatcherJob.Lease, CancellationToken.None);
            Assert.Contains(claimed, x => x.DedupKey == key);
        }

        var duringLease = await setup.Dispatcher.RunAsync(CancellationToken.None, clock.AddSeconds(30));
        var sentDuringLease = setup.Push.Sent.Count(s => s.Device == setup.Device);
        await setup.Dispatcher.RunAsync(CancellationToken.None, clock + NotificationDispatcherJob.Lease + TimeSpan.FromSeconds(1));

        Assert.Equal(0, sentDuringLease);
        Assert.Equal(OutboxStatuses.Sent, (await ItemAsync(setup, key)).Status);
        Assert.Single(setup.Push.Sent, s => s.Device == setup.Device);
    }
}
