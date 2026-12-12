using Application.Common.Settings;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ToolSnap.Notifications.Worker;

/// <summary>
/// Є файл ключа сервісного акаунта Firebase: <c>Firebase:ServiceAccountPath</c> або
/// <c>GOOGLE_APPLICATION_CREDENTIALS</c>. Шлях у відповідь не потрапляє.
/// </summary>
public sealed class FirebaseConfiguredCheck(FirebaseSettings settings) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var path = !string.IsNullOrWhiteSpace(settings.ServiceAccountPath)
            ? settings.ServiceAccountPath
            : Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS");

        var result = string.IsNullOrWhiteSpace(path)
            ? HealthCheckResult.Unhealthy("Firebase не налаштовано: не задано файл ключа.")
            : File.Exists(path)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Firebase не налаштовано: файлу ключа немає.");
        return Task.FromResult(result);
    }
}
