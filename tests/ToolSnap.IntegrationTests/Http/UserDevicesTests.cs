using System.Net.Http.Json;
using Api.DTOs;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Infrastructure.BackgroundJobs;
using Infrastructure.Persistence;
using Domain.Models.Users;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Кілька пристроїв користувача: push іде на всі активні, недійсні зникають.</summary>
[Collection(ApiCollection.Name)]
public class UserDevicesTests(ApiFactory factory)
{
    private sealed class Push : INotificationService
    {
        public HashSet<string> Invalid { get; } = [];
        public List<string> Sent { get; } = [];

        public Task<PushOutcome> SendPushAsync(string deviceId, PushMessage message, CancellationToken cancellationToken)
        {
            lock (Sent) Sent.Add(deviceId);
            return Task.FromResult(Invalid.Contains(deviceId) ? PushOutcome.InvalidToken : PushOutcome.Delivered);
        }
    }

    private static string Fid() => $"fid-{Guid.NewGuid():N}";

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client, Guid userId, string? token) =>
        client.PatchAsJsonAsync($"users/{userId}/fcm-token", new SetUserFcmTokenDto(token));

    /// <summary>Власник із двома телефонами (дві сесії) і по токену на кожному.</summary>
    private async Task<(TestCompany Company, HttpClient First, HttpClient Second, string A, string B)> TwoPhonesAsync()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var first = await company.LoginAsync(company.Owner.Email);
        var second = await company.LoginAsync(company.Owner.Email);
        var (a, b) = (Fid(), Fid());
        (await RegisterAsync(first, company.Owner.Id, a)).EnsureSuccessStatusCode();
        (await RegisterAsync(second, company.Owner.Id, b)).EnsureSuccessStatusCode();
        return (company, first, second, a, b);
    }

    private async Task<int> RunAsync(Push push, Guid owner, string key)
    {
        var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddScoped<INotificationService>(_ => push)));
        // Чужі сповіщення, що лишились у спільній базі, не мають заступати наші (ліміт 50 за прохід).
        using (var cleanup = host.Services.CreateScope())
            await cleanup.ServiceProvider.GetRequiredService<ApplicationDbContext>().NotificationOutbox
                .Where(x => x.Status == Domain.Models.Notifications.OutboxStatuses.Pending)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, Domain.Models.Notifications.OutboxStatuses.Skipped));

        using (var scope = host.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<Application.Common.Interfaces.ITenantControl>().DisableIsolation();
            await scope.ServiceProvider.GetRequiredService<INotificationOutbox>().EnqueueAsync(
                new UserId(owner), "test", key, null, "Заголовок", "Текст", "/tools", CancellationToken.None);
        }

        return await new NotificationDispatcherJob(
            host.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<NotificationDispatcherJob>.Instance)
            .RunAsync(CancellationToken.None);
    }

    private async Task<List<string>> TokensAsync(Guid owner)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (await context.UserDevices.AsNoTracking().Where(d => d.UserId == new UserId(owner)).ToListAsync())
            .Select(d => d.FcmToken).ToList();
    }

    [Fact]
    public async Task One_user_keeps_a_token_per_device_and_push_goes_to_all_of_them()
    {
        var (company, _, _, a, b) = await TwoPhonesAsync();
        var push = new Push();

        await RunAsync(push, company.Owner.Id, $"all:{Guid.NewGuid():N}");

        Assert.Equal(new[] { a, b }.Order(), (await TokensAsync(company.Owner.Id)).Order());
        Assert.Contains(a, push.Sent);
        Assert.Contains(b, push.Sent);
    }

    [Fact]
    public async Task Registering_again_from_the_same_session_replaces_the_token()
    {
        var (company, first, _, a, b) = await TwoPhonesAsync();
        var newer = Fid();

        (await RegisterAsync(first, company.Owner.Id, newer)).EnsureSuccessStatusCode();

        var tokens = await TokensAsync(company.Owner.Id);
        Assert.DoesNotContain(a, tokens);
        Assert.Contains(newer, tokens);
        Assert.Contains(b, tokens);
        Assert.Equal(2, tokens.Count);
    }

    [Fact]
    public async Task An_invalid_token_is_removed_and_the_other_device_still_gets_the_push()
    {
        var (company, _, _, a, b) = await TwoPhonesAsync();
        var push = new Push();
        push.Invalid.Add(a);

        var delivered = await RunAsync(push, company.Owner.Id, $"inv:{Guid.NewGuid():N}");

        Assert.True(delivered >= 1);
        Assert.Equal([b], await TokensAsync(company.Owner.Id));
    }

    [Fact]
    public async Task A_closed_session_stops_receiving_push()
    {
        var (company, first, second, a, b) = await TwoPhonesAsync();
        var sessions = await (await first.GetAsync($"users/{company.Owner.Id}/sessions"))
            .ReadAsync<List<UserSessionDto>>();
        var current = sessions.Single(s => s.IsCurrent);
        (await second.DeleteAsync($"users/{company.Owner.Id}/sessions/{current.Id}")).EnsureSuccessStatusCode();
        var push = new Push();

        await RunAsync(push, company.Owner.Id, $"closed:{Guid.NewGuid():N}");

        Assert.DoesNotContain(a, push.Sent);
        Assert.Contains(b, push.Sent);
    }

    [Fact]
    public async Task Logout_removes_the_device_of_this_session_at_once()
    {
        var (company, first, _, _, b) = await TwoPhonesAsync();
        var third = await TestCompany.RegisterAsync(factory);
        var token = Fid();
        (await RegisterAsync(third.Client, third.Owner.Id, token)).EnsureSuccessStatusCode();

        // Телефон без Firebase порожнього ідентифікатора не шле — досить самого виходу.
        (await third.Client.PostAsJsonAsync("auth/revoke", new RefreshTokenDto(third.Owner.RefreshToken)))
            .EnsureSuccessStatusCode();

        Assert.Empty(await TokensAsync(third.Owner.Id));
        Assert.Contains(b, await TokensAsync(company.Owner.Id));
    }

    [Fact]
    public async Task A_device_that_has_not_confirmed_its_session_for_long_gets_no_push_and_is_removed()
    {
        var (company, first, _, a, b) = await TwoPhonesAsync();
        var sessions = await (await first.GetAsync($"users/{company.Owner.Id}/sessions"))
            .ReadAsync<List<UserSessionDto>>();
        var stale = new UserSessionId(sessions.Single(s => s.IsCurrent).Id);
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().UserSessions
                .Where(s => s.Id == stale)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.LastUsedAt, DateTime.UtcNow.AddDays(-31)));
        var push = new Push();

        await RunAsync(push, company.Owner.Id, $"stale:{Guid.NewGuid():N}");

        Assert.DoesNotContain(a, push.Sent);
        Assert.Contains(b, push.Sent);
        Assert.Equal([b], await TokensAsync(company.Owner.Id));
    }

    [Fact]
    public async Task A_device_without_a_session_gets_no_push_and_is_removed()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var token = Fid();
        using (var scope = factory.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<Application.Common.Interfaces.ITenantControl>().DisableIsolation();
            await scope.ServiceProvider.GetRequiredService<IUserDevicesRepository>()
                .RegisterAsync(new UserId(company.Owner.Id), null, token, CancellationToken.None);
        }
        var push = new Push();

        await RunAsync(push, company.Owner.Id, $"nosession:{Guid.NewGuid():N}");

        Assert.DoesNotContain(token, push.Sent);
        Assert.Empty(await TokensAsync(company.Owner.Id));
    }

    [Fact]
    public async Task An_empty_token_forgets_only_this_device()
    {
        var (company, first, _, a, b) = await TwoPhonesAsync();

        (await RegisterAsync(first, company.Owner.Id, null)).EnsureSuccessStatusCode();

        Assert.Equal([b], await TokensAsync(company.Owner.Id));
    }

    [Fact]
    public async Task A_phone_that_moves_to_another_user_is_not_notified_for_the_old_one()
    {
        var one = await TestCompany.RegisterAsync(factory);
        var two = await TestCompany.RegisterAsync(factory);
        var shared = Fid();
        (await RegisterAsync(one.Client, one.Owner.Id, shared)).EnsureSuccessStatusCode();

        (await RegisterAsync(two.Client, two.Owner.Id, shared)).EnsureSuccessStatusCode();

        Assert.Empty(await TokensAsync(one.Owner.Id));
        Assert.Equal([shared], await TokensAsync(two.Owner.Id));
    }
}
