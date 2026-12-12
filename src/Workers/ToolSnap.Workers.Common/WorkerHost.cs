using Application.Common.Interfaces;
using Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace ToolSnap.Workers.Common;

/// <summary>Спільне для фонових сервісів: логи JSON, компанія без HTTP, health-checks.</summary>
public static class WorkerHost
{
    public const string ReadyTag = "ready";

    /// <summary>
    /// Логи — JSON у консоль (вбудований <c>AddJsonConsole</c>, без Serilog); база й шифрування з
    /// Infrastructure без JWT; компанія — <see cref="WorkerTenant"/>; перевірка бази для
    /// <c>/health/ready</c>.
    /// </summary>
    public static IHealthChecksBuilder AddWorkerBasics(this WebApplicationBuilder builder)
    {
        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole(options =>
        {
            options.IncludeScopes = true;
            options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
            options.UseUtcTimestamp = true;
        });

        // Ключ пошуку (Encryption:LookupKey) сервісам не потрібен: вони лише розшифровують.
        builder.Services.AddInfrastructureCore(builder.Configuration, requireLookupKey: false);
        builder.Services.AddScoped<WorkerTenant>();
        builder.Services.AddScoped<ICurrentTenant>(sp => sp.GetRequiredService<WorkerTenant>());
        builder.Services.AddScoped<ITenantControl>(sp => sp.GetRequiredService<WorkerTenant>());

        return builder.Services.AddHealthChecks()
            .AddCheck<DatabaseReadyCheck>("database", tags: [ReadyTag]);
    }

    /// <summary><c>/health/live</c> — процес живий; <c>/health/ready</c> — усі перевірки з тегом ready.</summary>
    public static void MapWorkerHealth(this WebApplication app)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(ReadyTag),
            ResponseWriter = WriteReport
        });
    }

    /// <summary>Коротка відповідь: стан і опис кожної перевірки, без винятків і секретів.</summary>
    private static Task WriteReport(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        return context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            checks = report.Entries.ToDictionary(
                e => e.Key,
                e => new { status = e.Value.Status.ToString(), description = e.Value.Description })
        });
    }

    /// <summary>
    /// <c>--health-check [url]</c>: процес сам опитує свій <c>/health/ready</c> і виходить з кодом
    /// 0 чи 1. Потрібно для healthcheck у docker compose: в образі aspnet немає curl.
    /// </summary>
    /// <returns><c>null</c>, якщо прапорця немає й треба запускати сервіс.</returns>
    public static async Task<int?> TryRunHealthProbeAsync(string[] args)
    {
        var index = Array.IndexOf(args, "--health-check");
        if (index < 0) return null;

        var url = index + 1 < args.Length ? args[index + 1] : "http://127.0.0.1:8080/health/ready";
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using var response = await http.GetAsync(url);
            return response.IsSuccessStatusCode ? 0 : 1;
        }
        catch (Exception)
        {
            return 1;
        }
    }
}
