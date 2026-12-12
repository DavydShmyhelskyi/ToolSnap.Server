using Infrastructure.BackgroundJobs;
using ToolSnap.Workers.Common;

namespace ToolSnap.Notifications.Worker;

/// <summary>
/// Сервіс сповіщень: розбирає <c>notification_outbox</c> і надсилає push через Firebase.
/// Назовні нічого не відкриває, крім <c>/health/live</c> і <c>/health/ready</c>.
/// </summary>
public class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (await WorkerHost.TryRunHealthProbeAsync(args) is { } probe)
            return probe;

        var app = Build(args);
        await app.RunAsync();
        return 0;
    }

    public static WebApplication Build(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddWorkerBasics()
            .AddCheck<FirebaseConfiguredCheck>("firebase", tags: [WorkerHost.ReadyTag]);

        // Розсилка — той самий клас, що працював в API (логіка повторів не змінилась).
        var pollSeconds = builder.Configuration.GetValue("Worker:PollSeconds", 5);
        builder.Services.AddHostedService(sp => new NotificationDispatcherJob(
            sp.GetRequiredService<IServiceScopeFactory>(),
            sp.GetRequiredService<ILogger<NotificationDispatcherJob>>())
        {
            Interval = TimeSpan.FromSeconds(Math.Max(1, pollSeconds))
        });

        var app = builder.Build();
        app.MapWorkerHealth();
        return app;
    }
}
