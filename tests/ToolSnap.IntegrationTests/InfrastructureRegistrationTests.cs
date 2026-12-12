using Application.Common.Interfaces;
using Application.Common.Settings;
using Infrastructure;
using Infrastructure.BackgroundJobs;
using Infrastructure.BlobStorage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ToolSnap.IntegrationTests;

/// <summary>
/// Крок 0 плану сервісів: реєстрація Infrastructure ділиться на частини, фонові завдання —
/// за прапорцем <c>BackgroundJobs:InProcess</c>, тека файлів — налаштування.
/// </summary>
public class InfrastructureRegistrationTests
{
    private static IConfiguration Config(params (string Key, string Value)[] extra)
    {
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=127.0.0.1;Database=unused",
            ["Encryption:Key"] = TestDatabase.EncryptionKey,
            ["Encryption:LookupKey"] = TestDatabase.LookupKey,
            ["Jwt:Secret"] = "registration-test-secret-0123456789-abcdefghij"
        };
        foreach (var (key, value) in extra)
            values[key] = value;
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static Type[] HostedJobs(IServiceCollection services) => services
        .Where(d => d.ServiceType == typeof(IHostedService))
        .Select(d => d.ImplementationType!)
        .ToArray();

    [Fact]
    public void In_process_dispatcher_delivers_ready_push_about_ten_seconds_after_detection()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        var job = new NotificationDispatcherJob(
            provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<NotificationDispatcherJob>.Instance);

        Assert.True(Detection.DetectionJobProcessor.ReadyPushDelay + job.Interval <= TimeSpan.FromSeconds(15),
            $"Push «результат готовий» запізнюється: прохід розсилки раз на {job.Interval.TotalSeconds} с.");
    }

    [Fact]
    public void Background_jobs_run_in_api_by_default()
    {
        var services = new ServiceCollection();
        services.AddInfrastructureServices(Config());

        var jobs = HostedJobs(services);
        Assert.Contains(typeof(DeadlineCheckerJob), jobs);
        Assert.Contains(typeof(NotificationDispatcherJob), jobs);
        Assert.Contains(typeof(SubscriptionReminderJob), jobs);
        Assert.Contains(typeof(SyncJournalCleanupJob), jobs);
    }

    [Fact]
    public void In_process_false_moves_only_delivery_out_of_api()
    {
        var services = new ServiceCollection();
        services.AddInfrastructureServices(Config(("BackgroundJobs:InProcess", "false")));

        // Доставку робить сервіс сповіщень; продюсери й очищення лишаються в API.
        var jobs = HostedJobs(services);
        Assert.DoesNotContain(typeof(NotificationDispatcherJob), jobs);
        Assert.Contains(typeof(DeadlineCheckerJob), jobs);
        Assert.Contains(typeof(SubscriptionReminderJob), jobs);
        Assert.Contains(typeof(SyncJournalCleanupJob), jobs);
    }

    [Fact]
    public void Core_needs_no_jwt_secret_and_starts_no_jobs()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=127.0.0.1;Database=unused",
            ["Encryption:Key"] = TestDatabase.EncryptionKey,
            ["Encryption:LookupKey"] = TestDatabase.LookupKey
        }).Build();
        var services = new ServiceCollection();

        services.AddInfrastructureCore(config);

        Assert.Empty(HostedJobs(services));
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(JwtSettings));
    }

    [Fact]
    public async Task File_storage_uses_configured_root()
    {
        var root = Path.Combine(Path.GetTempPath(), $"toolsnap-storage-{Guid.NewGuid():N}");
        try
        {
            var services = new ServiceCollection();
            services.AddInfrastructureCore(Config(("FileStorage:Root", root)));
            await using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();
            var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();

            await storage.UploadAsync(new MemoryStream([1, 2, 3]), "detections/a/b.jpg", CancellationToken.None);

            Assert.True(File.Exists(Path.Combine(root, "detections", "a", "b.jpg")));
            Assert.Equal(new byte[] { 1, 2, 3 },
                await storage.ReadAsync("detections/a/b.jpg", CancellationToken.None));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void File_storage_root_defaults_to_uploads()
        => Assert.Equal("uploads", new FileStorageSettings().Root);
}
