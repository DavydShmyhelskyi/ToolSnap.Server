using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ToolSnap.Workers.Common;
using Xunit;
using NotificationsProgram = ToolSnap.Notifications.Worker.Program;

namespace ToolSnap.IntegrationTests.Workers;

/// <summary>Крок 1: каркас сервісу сповіщень відповідає на /health/live і /health/ready.</summary>
public class NotificationsWorkerHealthTests : IAsyncLifetime
{
    public Task InitializeAsync() => TestDatabase.ReadyAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private static WebApplicationFactory<NotificationsProgram> Worker(string? firebaseKeyPath,
        string? connection = null)
        => new WebApplicationFactory<NotificationsProgram>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:DefaultConnection", connection ?? TestDatabase.ConnectionString);
            builder.UseSetting("Encryption:Key", TestDatabase.EncryptionKey);
            builder.UseSetting("Encryption:LookupKey", TestDatabase.LookupKey);
            builder.UseSetting("Firebase:ServiceAccountPath", firebaseKeyPath ?? "");
            // Розсилку тут не запускаємо: вона брала б записи спільної тестової бази в інших тестів.
            builder.ConfigureTestServices(services =>
            {
                foreach (var hosted in services.Where(d => d.ServiceType == typeof(IHostedService)).ToList())
                    services.Remove(hosted);
            });
        });

    [Fact]
    public async Task Live_answers_without_firebase_and_jwt()
    {
        await using var worker = Worker(firebaseKeyPath: null);

        var response = await worker.CreateClient().GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Ready_is_unhealthy_without_firebase_key_and_does_not_leak_paths()
    {
        await using var worker = Worker(firebaseKeyPath: Path.Combine(Path.GetTempPath(), "missing-key.json"));

        var response = await worker.CreateClient().GetAsync("/health/ready");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("firebase", body);
        Assert.DoesNotContain("missing-key", body);
    }

    [Fact]
    public async Task Ready_is_healthy_with_database_and_firebase_key()
    {
        var key = Path.GetTempFileName();
        try
        {
            await using var worker = Worker(key);

            var response = await worker.CreateClient().GetAsync("/health/ready");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        finally
        {
            File.Delete(key);
        }
    }

    [Fact]
    public async Task Ready_is_unhealthy_when_database_is_unreachable()
    {
        var key = Path.GetTempFileName();
        try
        {
            // Порт, де бази немає: перевірка має повернути 503, а не впасти.
            await using var worker = Worker(key,
                "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=2");

            var response = await worker.CreateClient().GetAsync("/health/ready");
            var body = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.DoesNotContain("Password", body);
        }
        finally
        {
            File.Delete(key);
        }
    }

    [Fact]
    public async Task Health_probe_flag_is_ignored_when_absent_and_fails_on_dead_url()
    {
        Assert.Null(await WorkerHost.TryRunHealthProbeAsync([]));
        Assert.Equal(1, await WorkerHost.TryRunHealthProbeAsync(["--health-check", "http://127.0.0.1:1/health/ready"]));
    }
}
