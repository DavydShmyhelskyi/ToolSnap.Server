using Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Api.Modules;

/// <summary>
/// <c>/health/live</c> і <c>/health/ready</c> (база доступна) — для healthcheck у docker compose.
/// Даних і секретів відповідь не містить.
/// </summary>
public static class HealthModule
{
    public static void AddApiHealthChecks(this IServiceCollection services)
        => services.AddHealthChecks().AddCheck<ApiDatabaseCheck>("database", tags: ["ready"]);

    public static void MapApiHealth(this WebApplication app)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") })
            .AllowAnonymous();
    }

    /// <summary>
    /// <c>--health-check [url]</c>: процес опитує власний <c>/health/ready</c> і виходить з кодом 0
    /// чи 1 (в образі aspnet немає curl).
    /// </summary>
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

    private sealed class ApiDatabaseCheck(IServiceScopeFactory scopeFactory) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                return await db.Database.CanConnectAsync(cancellationToken)
                    ? HealthCheckResult.Healthy()
                    : HealthCheckResult.Unhealthy("База недоступна.");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return HealthCheckResult.Unhealthy($"База недоступна ({ex.GetType().Name}).");
            }
        }
    }
}
