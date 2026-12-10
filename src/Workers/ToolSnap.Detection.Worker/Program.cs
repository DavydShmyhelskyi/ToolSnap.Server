using Application;
using ToolSnap.Workers.Common;

namespace ToolSnap.Detection.Worker;

/// <summary>
/// Сервіс розпізнавання: бере завдання з <c>detection_jobs</c>, викликає Gemini з обмеженням
/// частоти, повторами й кешем, зберігає результат. Назовні — лише health-маршрути.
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
            .AddCheck<GeminiConfiguredCheck>("gemini", tags: [WorkerHost.ReadyTag])
            .AddCheck<UploadsReadableCheck>("uploads", tags: [WorkerHost.ReadyTag]);

        // Команда читання фото сесії (MediatR) і сам Gemini.
        builder.Services.AddApplicationServices();
        builder.Services.AddDetection(builder.Configuration);
        builder.Services.AddDetectionProcessor();

        var app = builder.Build();
        app.MapWorkerHealth();
        return app;
    }
}
