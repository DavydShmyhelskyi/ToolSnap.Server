using Application.Common.Settings;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ToolSnap.Detection.Worker;

/// <summary>Задано ключ Gemini (значення у відповідь не потрапляє).</summary>
public sealed class GeminiConfiguredCheck(GeminiSettings settings) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        => Task.FromResult(string.IsNullOrWhiteSpace(settings.ApiKey)
            ? HealthCheckResult.Unhealthy("Не задано ключ Gemini.")
            : HealthCheckResult.Healthy());
}

/// <summary>Тека фото (спільний том) існує й читається.</summary>
public sealed class UploadsReadableCheck(FileStorageSettings settings) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!Directory.Exists(settings.Root))
                return Task.FromResult(HealthCheckResult.Unhealthy("Теки фото немає."));
            _ = Directory.EnumerateFileSystemEntries(settings.Root).FirstOrDefault();
            return Task.FromResult(HealthCheckResult.Healthy());
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy("Тека фото не читається."));
        }
    }
}
